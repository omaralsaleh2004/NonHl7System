using Microsoft.EntityFrameworkCore;
using System1Integration.Data;
using System1Integration.Dto;
using System1Integration.Model;

namespace System1Integration.Services
{
    public class PatientIntegrationService
    {
        private readonly DataContext _context;

        public PatientIntegrationService(DataContext context)
        {
            _context = context;
        }

        public async Task<(bool Success, string Message)> RegisterPatientAsync(
    IntegrationRequestDto requestDto,
    CancellationToken cancellationToken = default)
        {
            var patientDto = requestDto.Patient;

            if (patientDto == null ||
                string.IsNullOrWhiteSpace(patientDto.SourcePatientId))
                return (false, "Patient ID is required.");

            if (string.IsNullOrWhiteSpace(patientDto.VisitNumber))
                return (false, "Visit number is required.");

            var incomingId = patientDto.SourcePatientId.Trim();
            var visitNumber = patientDto.VisitNumber.Trim();

            var existingPatient = await _context.Patients
                .FirstOrDefaultAsync(
                    p => p.SourcePatientId == incomingId,
                    cancellationToken);

            if (existingPatient != null)
                return (false, "Patient already exists.");

            var existingVisit = await _context.PatientVisits
                .AnyAsync(
                    v => v.VisitNumber == visitNumber,
                    cancellationToken);

            if (existingVisit)
                return (false, $"Visit {visitNumber} already exists.");

            Doctor? doctor = null;

            if (!string.IsNullOrWhiteSpace(patientDto.DoctorExternalId))
            {
                doctor = await _context.Doctors
                    .FirstOrDefaultAsync(
                        d => d.ExternalDoctorId == patientDto.DoctorExternalId,
                        cancellationToken);

                if (doctor == null)
                    return (false, $"Doctor {patientDto.DoctorExternalId} was not found.");
            }

            var patientClass = patientDto.PatientClass switch
            {
                "OutPatient" => PatientClass.OutPatient,
                "Emergency" => PatientClass.Emergency,
                _ => (PatientClass?)null
            };

            if (patientClass == null)
                return (false, $"Unsupported patient class: {patientDto.PatientClass}");

            var patient = new Patient
            {
                SourcePatientId = incomingId,
                FirstName = patientDto.FirstName,
                LastName = patientDto.LastName,
                DateOfBirth = patientDto.DateOfBirth,
                Gender = patientDto.Gender,
                Address = patientDto.Address,
                PhoneNumber = patientDto.PhoneNumber
            };

            var visit = new PatientVisit
            {
                Patient = patient,
                Doctor = doctor,
                PatientClass = patientClass.Value,
                AssignedLocation = patientDto.AssignedLocation,
                VisitNumber = visitNumber,
                VisitDate = DateTime.UtcNow,
                Status = VisitStatus.Registered
            };

            await using var transaction =
                await _context.Database.BeginTransactionAsync(cancellationToken);

            try
            {
                _context.Patients.Add(patient);
                _context.PatientVisits.Add(visit);

                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }

            return (true, "Patient registration completed successfully.");
        }

        public async Task<(bool Success, string Message)> AdmitPatientAsync(
    AdmitPatientMessageDto requestDto,
    CancellationToken cancellationToken = default)
        {
            if (requestDto?.Payload?.Admission == null)
                return (false, "Admission data is required.");

            var admission = requestDto.Payload.Admission;

            if (string.IsNullOrWhiteSpace(admission.SourcePatientId))
                return (false, "Patient ID is required.");

            if (string.IsNullOrWhiteSpace(admission.VisitNumber))
                return (false, "Visit number is required.");

            var incomingId = admission.SourcePatientId.Trim();
            var visitNumber = admission.VisitNumber.Trim();

            var existingPatient = await _context.Patients
                .FirstOrDefaultAsync(
                    p => p.SourcePatientId == incomingId,
                    cancellationToken);

            if (existingPatient == null)
                return (false, "Patient does not exist. Register the patient first.");

            var existingVisit = await _context.PatientVisits
                .Include(v => v.Patient)
                .FirstOrDefaultAsync(
                    v => v.VisitNumber == visitNumber,
                    cancellationToken);

            if (existingVisit == null)
                return (false, "Visit does not exist. Register the visit first.");

            if (existingVisit.Patient.SourcePatientId != incomingId)
                return (false, "This visit does not belong to the specified patient.");

            if (existingVisit.Status != VisitStatus.Registered)
                return (false,
                    $"Cannot admit this visit. Current status: {existingVisit.Status}.");

            Doctor? doctor = null;

            if (!string.IsNullOrWhiteSpace(admission.DoctorExternalId))
            {
                doctor = await _context.Doctors
                    .FirstOrDefaultAsync(
                        d => d.ExternalDoctorId == admission.DoctorExternalId,
                        cancellationToken);

                if (doctor == null)
                    return (false,
                        $"Doctor {admission.DoctorExternalId} was not found.");
            }

            existingVisit.Doctor = doctor;
            existingVisit.PatientClass = admission.PatientClass;
            existingVisit.AssignedLocation = admission.DepartmentCode;
            existingVisit.VisitDate = admission.AdmissionDate;
            existingVisit.Status = VisitStatus.Admitted;

            await _context.SaveChangesAsync(cancellationToken);

            Console.WriteLine("PATIENT VISIT ADMITTED SUCCESSFULLY.");
            Console.WriteLine($"Visit Number: {visitNumber}");

            return (true, "Patient visit admitted successfully.");
        }


        public async Task<(bool Success, string Message)> TransferPatientAsync(
            TransferPatientMessageDto requestDto,
            CancellationToken cancellationToken = default)
        {
            // 1. Validate payload
            if (requestDto?.Payload == null ||
                string.IsNullOrWhiteSpace(requestDto.Payload.SourcePatientId))
            {
                return (false, "Patient ID is required.");
            }

            var incomingId = requestDto.Payload.SourcePatientId.Trim();

            Console.WriteLine($"ADT^A02 Incoming ID: [{incomingId}]");

            // 2. Find existing patient
            var patient = await _context.Patients
                .FirstOrDefaultAsync(
                    p => p.SourcePatientId == incomingId,
                    cancellationToken);

            if (patient == null)
                return (false, $"Patient {incomingId} was not found.");

            // 3. Validate visit number
            if (string.IsNullOrWhiteSpace(requestDto.Payload.VisitNumber))
                return (false, "Visit number is required.");

            var visitNumber = requestDto.Payload.VisitNumber.Trim();

            // 4. Find existing visit
            var visit = await _context.PatientVisits
                .FirstOrDefaultAsync(
                    v => v.VisitNumber == visitNumber && v.Patient.PatientId == patient.PatientId,
                    cancellationToken);

            if (visit == null)
                return (false, $"Visit {visitNumber} was not found.");


            // 6. Check visit status
            if (visit.Status != VisitStatus.Admitted)
                return (false, "Only admitted patients can be transferred.");

            // 7. Validate new location
            var location = requestDto.Payload.NewLocation;

            if (location == null ||
                string.IsNullOrWhiteSpace(location.DepartmentCode) ||
                string.IsNullOrWhiteSpace(location.RoomNumber) ||
                string.IsNullOrWhiteSpace(location.BedNumber))
            {
                return (false, "Complete new location information is required.");
            }

            var newLocation = string.Join("^",
                location.DepartmentCode.Trim(),
                location.RoomNumber.Trim(),
                location.BedNumber.Trim());

            var previousLocation = visit.AssignedLocation;

            // 8. Check if location is the same
            if (string.Equals(
                previousLocation,
                newLocation,
                StringComparison.OrdinalIgnoreCase))
            {
                return (false, "Patient is already assigned to this location.");
            }

            // 9. Validate transfer date
            if (requestDto.Payload.TransferDate == default)
                return (false, "Transfer date is required.");

            // 10. Update location and save transfer history
            await using var transaction =
                await _context.Database.BeginTransactionAsync(cancellationToken);

            try
            {
                var transfer = new PatientTransfer
                {
                    PatientVisit = visit,
                    PreviousLocation = previousLocation,
                    NewLocation = newLocation,
                    TransferDate = requestDto.Payload.TransferDate
                };

                visit.AssignedLocation = newLocation;

                _context.PatientTransfers.Add(transfer);

                await _context.SaveChangesAsync(cancellationToken);

                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }

            Console.WriteLine(
                $"ADT^A02 TRANSFER COMPLETED: {previousLocation} -> {newLocation}");

            return (true, "Patient transfer completed successfully.");
        }


        public async Task<(bool Success, string Message)> DischargePatientAsync(
            DischargePatientMessageDto requestDto,
            CancellationToken cancellationToken = default)
        {
            // 1. Validate payload
            if (requestDto?.Payload == null ||
                string.IsNullOrWhiteSpace(requestDto.Payload.SourcePatientId))
            {
                return (false, "Patient ID is required.");
            }

            var incomingId = requestDto.Payload.SourcePatientId.Trim();

            Console.WriteLine($"ADT^A03 Incoming ID: [{incomingId}]");

            // 2. Find existing patient
            var patient = await _context.Patients
                .FirstOrDefaultAsync(
                    p => p.SourcePatientId == incomingId,
                    cancellationToken);

            if (patient == null)
                return (false, $"Patient {incomingId} was not found.");

            // 3. Validate visit number
            if (string.IsNullOrWhiteSpace(requestDto.Payload.VisitNumber))
                return (false, "Visit number is required.");

            var visitNumber = requestDto.Payload.VisitNumber.Trim();

            // 4. Find existing visit
            var visit = await _context.PatientVisits
                .FirstOrDefaultAsync(
                    v => v.VisitNumber == visitNumber,
                    cancellationToken);

            if (visit == null)
                return (false, $"Visit {visitNumber} was not found.");

            // 5. Verify visit ownership
            if (visit.PatientId != patient.PatientId)
                return (false, "This visit does not belong to the specified patient.");

            // 6. Check visit status
            if (visit.Status != VisitStatus.Admitted)
                return (false, "Only admitted visits can be discharged.");

            // 7. Check patient class
            if (visit.PatientClass != PatientClass.InPatient)
            {
                return (false,
                    "Only inpatient visits can be discharged using ADT^A03.");
            }

            // 8. Validate discharge date
            if (requestDto.Payload.DischargeDate == default)
                return (false, "Discharge date is required.");

            // 9. Update visit and save
            await using var transaction =
                await _context.Database.BeginTransactionAsync(cancellationToken);

            try
            {
                visit.Status = VisitStatus.Discharged;

                // If PatientVisit has a DischargeDate property:
                // visit.DischargeDate = requestDto.Payload.DischargeDate;

                await _context.SaveChangesAsync(cancellationToken);

                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }

            Console.WriteLine(
                $"ADT^A03 DISCHARGE COMPLETED: {visitNumber}");

            return (true, "Patient discharge completed successfully.");
        }



        public async Task<(bool Success, string Message)> ChangePatientClassToInpatientAsync(
            ChangePatientClassMessageDto request,
            CancellationToken cancellationToken = default)
        {
            if (request?.Payload == null)
                return (false, "Invalid request payload.");

            var payload = request.Payload;

            if (string.IsNullOrWhiteSpace(payload.MessageId))
                return (false, "Message ID is required.");

            if (string.IsNullOrWhiteSpace(payload.SourcePatientId))
                return (false, "Patient ID is required.");

            if (string.IsNullOrWhiteSpace(payload.VisitNumber))
                return (false, "Visit number is required.");

            var patient = await _context.Patients.FirstOrDefaultAsync(
                p => p.SourcePatientId == payload.SourcePatientId,
                cancellationToken);

            if (patient == null)
                return (false, $"Patient with ID {payload.SourcePatientId} was not found.");

            var visit = await _context.PatientVisits.FirstOrDefaultAsync(
                v => v.VisitNumber == payload.VisitNumber,
                cancellationToken);

            if (visit == null)
                return (false, $"Visit {payload.VisitNumber} was not found.");

            if (visit.PatientId != patient.PatientId)
                return (false, "This visit does not belong to the specified patient.");

            if (visit.Status != VisitStatus.Registered)
                return (false, "Only registered visits can be changed to inpatient.");

            if (visit.PatientClass != PatientClass.OutPatient)
                return (false, "Only outpatient visits can be changed to inpatient.");

            if (payload.NewLocation == null ||
                string.IsNullOrWhiteSpace(payload.NewLocation.DepartmentCode) ||
                string.IsNullOrWhiteSpace(payload.NewLocation.RoomNumber) ||
                string.IsNullOrWhiteSpace(payload.NewLocation.BedNumber))
            {
                return (false, "A complete inpatient location is required.");
            }

            visit.PatientClass = PatientClass.InPatient;
            visit.Status = VisitStatus.Admitted;

            visit.AssignedLocation = string.Join("^",
                payload.NewLocation.DepartmentCode.Trim(),
                payload.NewLocation.RoomNumber.Trim(),
                payload.NewLocation.BedNumber.Trim());

            await _context.SaveChangesAsync(cancellationToken);

            return (true, "Patient class successfully changed to inpatient.");
        }


        public async Task<(bool Success, string Message)> ChangePatientClassToOutpatientAsync(
            ChangePatientClassMessageDto request,
            CancellationToken cancellationToken = default)
        {
            if (request?.Payload == null)
                return (false, "Invalid request payload.");

            var payload = request.Payload;

            if (string.IsNullOrWhiteSpace(payload.MessageId))
                return (false, "Message ID is required.");

            if (string.IsNullOrWhiteSpace(payload.SourcePatientId))
                return (false, "Patient ID is required.");

            if (string.IsNullOrWhiteSpace(payload.VisitNumber))
                return (false, "Visit number is required.");

            var patient = await _context.Patients.FirstOrDefaultAsync(
                p => p.SourcePatientId == payload.SourcePatientId,
                cancellationToken);

            if (patient == null)
                return (false, $"Patient with ID {payload.SourcePatientId} was not found.");

            var visit = await _context.PatientVisits.FirstOrDefaultAsync(
                v => v.PatientId == patient.PatientId &&
                     v.VisitNumber == payload.VisitNumber,
                cancellationToken);

            if (visit == null)
                return (false, $"Visit {payload.VisitNumber} was not found.");

            if (visit.PatientId != patient.PatientId)
                return (false, "This visit does not belong to the specified patient.");

            if (visit.Status != VisitStatus.Admitted)
                return (false, "Only admitted visits can be changed to outpatient.");

            if (visit.PatientClass != PatientClass.InPatient)
                return (false, "Only inpatient visits can be changed to outpatient.");

            if (payload.NewLocation == null ||
                string.IsNullOrWhiteSpace(payload.NewLocation.DepartmentCode) ||
                string.IsNullOrWhiteSpace(payload.NewLocation.RoomNumber) ||
                string.IsNullOrWhiteSpace(payload.NewLocation.BedNumber))
            {
                return (false, "A complete outpatient location is required.");
            }

            visit.PatientClass = PatientClass.OutPatient;
            visit.Status = VisitStatus.Registered;

            visit.AssignedLocation = string.Join("^",
                payload.NewLocation.DepartmentCode.Trim(),
                payload.NewLocation.RoomNumber.Trim(),
                payload.NewLocation.BedNumber.Trim());

            await _context.SaveChangesAsync(cancellationToken);

            Console.WriteLine(
                $"ADT^A07: Patient {payload.SourcePatientId} changed to outpatient.");

            return (true, "Patient class successfully changed to outpatient.");
        }


        public async Task<(bool Success, string Message)> UpdatePatientAsync(
            UpdatePatientMessageDto request,
            CancellationToken cancellationToken = default)
        {
            Console.WriteLine("Received ADT^A08 from Middleware.");

            if (request?.Payload == null)
                return (false, "Patient update payload is required.");

            var payload = request.Payload;

            // 1. Validate patient ID
            if (string.IsNullOrWhiteSpace(payload.SourcePatientId))
                return (false, "Patient ID is required.");

            // 2. Find existing patient
            var patient = await _context.Patients
                .FirstOrDefaultAsync(
                    p => p.SourcePatientId == payload.SourcePatientId,
                    cancellationToken);

            if (patient == null)
                return (false, $"Patient with ID {payload.SourcePatientId} was not found.");

            // 3. Check that at least one field was provided
            bool hasUpdates =
                !string.IsNullOrWhiteSpace(payload.FirstName) ||
                !string.IsNullOrWhiteSpace(payload.LastName) ||
                payload.DateOfBirth != default ||
                !string.IsNullOrWhiteSpace(payload.Gender) ||
                !string.IsNullOrWhiteSpace(payload.PhoneNumber) ||
                !string.IsNullOrWhiteSpace(payload.Address);

            if (!hasUpdates)
            {
                return (false,
                    "At least one patient demographic field must be provided.");
            }

            // 4. Validate gender before updating anything
            if (!string.IsNullOrWhiteSpace(payload.Gender) &&
                payload.Gender is not ("Male" or "Female" or "Unknown"))
            {
                return (false, "Invalid gender value.");
            }

            // 5. Update only supplied fields
            if (!string.IsNullOrWhiteSpace(payload.FirstName))
                patient.FirstName = payload.FirstName;

            if (!string.IsNullOrWhiteSpace(payload.LastName))
                patient.LastName = payload.LastName;

            if (payload.DateOfBirth != default)
                patient.DateOfBirth = DateOnly.FromDateTime(payload.DateOfBirth);

            if (!string.IsNullOrWhiteSpace(payload.Gender))
                patient.Gender = payload.Gender;

            if (!string.IsNullOrWhiteSpace(payload.PhoneNumber))
                patient.PhoneNumber = payload.PhoneNumber;

            if (!string.IsNullOrWhiteSpace(payload.Address))
                patient.Address = payload.Address;

            // 6. Save changes
            await _context.SaveChangesAsync(cancellationToken);

            Console.WriteLine(
                $"ADT^A08: Patient {payload.SourcePatientId} updated successfully.");

            return (true, "Patient information updated successfully.");
        }


        public async Task<(bool Success, string Message)> CancelAdmissionAsync(
    CancelVisitMessageDto request,
    CancellationToken cancellationToken = default)
        {
            Console.WriteLine("Received ADT^A11 from Middleware.");

            if (request?.Payload == null)
                return (false, "Invalid cancellation request.");

            var payload = request.Payload;

            if (request.MessageType != "ADT^A11")
                return (false, "Invalid message type.");

            if (string.IsNullOrWhiteSpace(payload.MessageId))
                return (false, "Message ID is required.");

            if (string.IsNullOrWhiteSpace(payload.SourcePatientId))
                return (false, "Patient ID is required.");

            if (string.IsNullOrWhiteSpace(payload.VisitNumber))
                return (false, "Visit number is required.");

            var patient = await _context.Patients
                .FirstOrDefaultAsync(
                    p => p.SourcePatientId == payload.SourcePatientId,
                    cancellationToken);

            if (patient == null)
                return (false, "Patient was not found.");

            var visit = await _context.PatientVisits
                .FirstOrDefaultAsync(
                    v => v.PatientId == patient.PatientId &&
                         v.VisitNumber == payload.VisitNumber,
                    cancellationToken);

            if (visit == null)
                return (false, "Visit was not found.");

            if (visit.PatientClass != PatientClass.InPatient ||
                visit.Status != VisitStatus.Admitted)
            {
                return (false,
                    "Only admitted visits can have their admission cancelled.");
            }

            visit.PatientClass = PatientClass.OutPatient;
            visit.Status = VisitStatus.Registered;

            await _context.SaveChangesAsync(cancellationToken);

            Console.WriteLine(
                $"ADT^A11: Admission cancelled for visit {payload.VisitNumber}.");

            return (true, "Admission cancelled successfully.");
        }

        public async Task<(bool Success, string Message)> CancelTransferAsync(
    CancelVisitMessageDto request,
    CancellationToken cancellationToken = default)
        {
            Console.WriteLine("Received ADT^A12 from Middleware.");

            if (request?.Payload == null)
                return (false, "Invalid request payload.");

            var payload = request.Payload;

            if (request.MessageType != "ADT^A12")
                return (false, "Invalid message type.");

            if (string.IsNullOrWhiteSpace(payload.MessageId))
                return (false, "Message ID is required.");

            if (string.IsNullOrWhiteSpace(payload.SourcePatientId))
                return (false, "Patient ID is required.");

            if (string.IsNullOrWhiteSpace(payload.VisitNumber))
                return (false, "Visit number is required.");

            var patient = await _context.Patients.FirstOrDefaultAsync(
                p => p.SourcePatientId == payload.SourcePatientId,
                cancellationToken);

            if (patient == null)
                return (false,
                    $"Patient with ID {payload.SourcePatientId} was not found.");

            var visit = await _context.PatientVisits.FirstOrDefaultAsync(
                v => v.VisitNumber == payload.VisitNumber,
                cancellationToken);

            if (visit == null)
                return (false, $"Visit {payload.VisitNumber} was not found.");

            if (visit.PatientId != patient.PatientId)
                return (false,
                    "This visit does not belong to the specified patient.");

            var transfer = await _context.PatientTransfers
                .Where(t =>
                    t.PatientVisitId == visit.PatientVisitId &&
                    !t.IsCancelled)
                .OrderByDescending(t => t.TransferDate)
                .ThenByDescending(t => t.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (transfer == null)
                return (false, "No active transfer was found to cancel.");

            if (visit.AssignedLocation != transfer.NewLocation)
                return (false,
                    "The patient's current location does not match the transfer destination.");

            // Restore the previous location.
            visit.AssignedLocation = transfer.PreviousLocation;

            // Mark the transfer as cancelled.
            transfer.IsCancelled = true;

            await _context.SaveChangesAsync(cancellationToken);

            Console.WriteLine(
                $"ADT^A12: Transfer cancelled for visit {payload.VisitNumber}.");

            return (true, "Transfer cancelled successfully.");
        }



        public async Task<(bool Success, string Message)> CancelDischargeAsync(
    CancelVisitMessageDto request,
    CancellationToken cancellationToken = default)
        {
            Console.WriteLine("Received ADT^A13 from Middleware.");

            if (request?.Payload == null)
                return (false, "Invalid request payload.");

            var payload = request.Payload;

            if (request.MessageType != "ADT^A13")
                return (false, "Invalid message type.");

            if (string.IsNullOrWhiteSpace(payload.MessageId))
                return (false, "Message ID is required.");

            if (string.IsNullOrWhiteSpace(payload.SourcePatientId))
                return (false, "Patient ID is required.");

            if (string.IsNullOrWhiteSpace(payload.VisitNumber))
                return (false, "Visit number is required.");

            var patient = await _context.Patients.FirstOrDefaultAsync(
                p => p.SourcePatientId == payload.SourcePatientId,
                cancellationToken);

            if (patient == null)
                return (false,
                    $"Patient with ID {payload.SourcePatientId} was not found.");

            var visit = await _context.PatientVisits.FirstOrDefaultAsync(
                v => v.PatientId == patient.PatientId &&
                     v.VisitNumber == payload.VisitNumber,
                cancellationToken);

            if (visit == null)
                return (false,
                    $"Visit {payload.VisitNumber} was not found for this patient.");

            if (visit.PatientClass != PatientClass.InPatient)
                return (false,
                    "Only inpatient visits can have their discharge cancelled.");

            if (visit.Status != VisitStatus.Discharged)
                return (false,
                    "Only discharged visits can have their discharge cancelled.");

            // Restore the visit status.
            visit.Status = VisitStatus.Admitted;

            await _context.SaveChangesAsync(cancellationToken);

            Console.WriteLine(
                $"ADT^A13: Discharge cancelled for visit {payload.VisitNumber}.");

            return (true, "Discharge cancelled successfully.");
        }





    }
}
