using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using System.Net.Http.Json;
using System1Integration.Data;
using System1Integration.Dto;
using System1Integration.Model;
using Microsoft.EntityFrameworkCore;

namespace System1Integration.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class PatientsController : ControllerBase
    {
        private readonly DataContext _context;
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;

        public PatientsController(
            DataContext context,
            IConfiguration configuration,
            HttpClient httpClient)
        {
            _context = context;
            _configuration = configuration;
            _httpClient = httpClient;
        }


        [HttpPost("admit")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> AdmitPatient(
      [FromBody] CreatePatientDto patient,
      CancellationToken cancellationToken)
        {
            var messageId = Guid.NewGuid().ToString();
            var sourcePatientId = Guid.NewGuid().ToString();

            var integrationUrl =
                _configuration["IntegrationMiddleware:Url"]!;

            // 1. Create integration request.
            var integrationRequest = new IntegrationRequestDto
            {
                MessageId = messageId,
                MessageType = "ADT^A01",
                Patient = new PatientPayloadDto
                {
                    SourcePatientId = sourcePatientId,
                    FirstName = patient.FirstName,
                    LastName = patient.LastName,
                    DateOfBirth = patient.DateOfBirth,
                    Gender = patient.Gender,
                    PhoneNumber = patient.PhoneNumber,
                    Address = patient.Address,
                    DoctorExternalId = patient.DoctorExternalId,
                    PatientClass = patient.PatientClass.ToString(),
                    AssignedLocation = patient.AssignedLocation,
                    VisitNumber = patient.VisitNumber
                }
            };

            // 2. Create generic integration envelope.
            var integrationMessage = new IntegrationMessageDto
            {
                MessageType = "ADT^A01",
                Payload = integrationRequest
            };

            try
            {
                // 3. Send JSON to Middleware.
                var endpoint =
                    $"{integrationUrl.TrimEnd('/')}/api/Integration/json";

                var response = await _httpClient.PostAsJsonAsync(
                    endpoint,
                    integrationMessage,
                    cancellationToken);
                var responseBody = await response.Content.ReadAsStringAsync();
                Console.WriteLine("Response for system1: " + responseBody);
                var middlewareResult =
                  await response.Content.ReadFromJsonAsync<ResponseMessageDto>(
                      cancellationToken: cancellationToken);

                if (middlewareResult == null)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A01",
                        Status = MessageStatus.Failed,
                        Message = "Middleware returned an empty response."
                    });
                }

                // 4. Check HTTP response.
                if (!response.IsSuccessStatusCode)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        Status = MessageStatus.Failed,
                        Message = middlewareResult.Message,
                        MessageType = integrationMessage.MessageType
                    });
                }

                // 5. Read Middleware response.

                // 6. Validate response MessageId.
                if (middlewareResult.MessageId != messageId)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = integrationMessage.MessageType,
                        Status = MessageStatus.Failed,
                        Message = "Middleware returned an invalid message ID."
                    });
                }

                // 7. Check processing status.
                if (middlewareResult.Status != MessageStatus.Completed)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = integrationMessage.MessageType,
                        Status = MessageStatus.Failed,
                        Message = middlewareResult.Message ?? "Patient registration failed."
                    });
                }

                // 8. Return success.
                return Ok(new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = integrationMessage.MessageType,
                    Status = MessageStatus.Completed,
                    Message = "Patient registered successfully."
                });
            }
            catch (HttpRequestException)
            {
                return StatusCode(502, new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^01",
                    Status = MessageStatus.Failed,
                    Message = "Could not connect to integration middleware."
                });
            }
            catch (JsonException)
            {
                return StatusCode(502, new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^01",
                    Status = MessageStatus.Failed,
                    Message = "Middleware returned an invalid JSON response."
                });
            }
        }


        [HttpPost("register")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> RegisterPatient(
            [FromBody] CreatePatientDto patient,
            CancellationToken cancellationToken)
        {
            // 1. Validate patient class.
            if (patient.PatientClass != PatientClass.OutPatient &&
                patient.PatientClass != PatientClass.Emergency)
            {
                return BadRequest(new ResponseMessageDto
                {
                    MessageId = "",
                    MessageType = "ADT^A04",
                    Status = MessageStatus.Failed,
                    Message = "A04 supports only OutPatient or Emergency."
                });
            }

            var messageId = Guid.NewGuid().ToString();
            var sourcePatientId = Guid.NewGuid().ToString();

            var integrationUrl =
                _configuration["IntegrationMiddleware:Url"]!;

            // 2. Create integration request.
            var integrationRequest = new IntegrationRequestDto
            {
                MessageId = messageId,
                MessageType = "ADT^A04",
                Patient = new PatientPayloadDto
                {
                    SourcePatientId = sourcePatientId,
                    FirstName = patient.FirstName,
                    LastName = patient.LastName,
                    DateOfBirth = patient.DateOfBirth,
                    Gender = patient.Gender,
                    PhoneNumber = patient.PhoneNumber,
                    Address = patient.Address,
                    DoctorExternalId = patient.DoctorExternalId,
                    PatientClass = patient.PatientClass.ToString(),
                    AssignedLocation = patient.AssignedLocation,
                    VisitNumber = patient.VisitNumber
                }
            };

            // 3. Create generic integration envelope.
            var integrationMessage = new IntegrationMessageDto
            {
                MessageType = "ADT^A04",
                Payload = integrationRequest
            };

            try
            {
                // 4. Send JSON to Middleware.
                var endpoint =
                    $"{integrationUrl.TrimEnd('/')}/api/Integration/json";

                var response = await _httpClient.PostAsJsonAsync(
                    endpoint,
                    integrationMessage,
                    cancellationToken);

                // 5. Read Middleware response once.
                var responseBody = await response.Content.ReadAsStringAsync(
                    cancellationToken);

                Console.WriteLine("Response for System1: " + responseBody);

                var middlewareResult =
                    JsonSerializer.Deserialize<ResponseMessageDto>(
                        responseBody,
                        new JsonSerializerOptions(JsonSerializerDefaults.Web));

                if (middlewareResult == null)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A04",
                        Status = MessageStatus.Failed,
                        Message = "Middleware returned an empty response."
                    });
                }

                // 6. Check HTTP response.
                if (!response.IsSuccessStatusCode)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A04",
                        Status = MessageStatus.Failed,
                        Message = middlewareResult.Message
                    });
                }

                // 7. Validate response MessageId.
                if (middlewareResult.MessageId != messageId)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A04",
                        Status = MessageStatus.Failed,
                        Message = "Middleware returned an invalid message ID."
                    });
                }

                // 8. Check processing status.
                if (middlewareResult.Status != MessageStatus.Completed)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A04",
                        Status = MessageStatus.Failed,
                        Message = middlewareResult.Message ??
                            "Patient registration failed."
                    });
                }

                // 9. Return success response.
                return Ok(new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A04",
                    Status = MessageStatus.Completed,
                    Message = "Patient registered successfully."
                });
            }
            catch (HttpRequestException)
            {
                return StatusCode(502, new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A04",
                    Status = MessageStatus.Failed,
                    Message = "Could not connect to integration middleware."
                });
            }
            catch (JsonException)
            {
                return StatusCode(502, new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A04",
                    Status = MessageStatus.Failed,
                    Message = "Middleware returned an invalid JSON response."
                });
            }
        }


        [HttpPost("from-hl7")]
        public async Task<IActionResult> ReceivePatientFromHl7(
         [FromBody] IntegrationRequestDto requestDto,
         CancellationToken cancellationToken)
        {
            Console.WriteLine(
            $"TRANSFORMER EXTRACTED ID: [{requestDto.Patient.SourcePatientId}]");

            if (requestDto.Patient == null ||
                string.IsNullOrWhiteSpace(requestDto.Patient.SourcePatientId))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Patient ID is required."
                });
            }

            var incomingId = requestDto.Patient.SourcePatientId.Trim();

            Console.WriteLine($"Incoming ID: [{incomingId}]");

            // 1. Check whether patient already exists
            var existingPatient = await _context.Patients
                .FirstOrDefaultAsync(
                    p => p.SourcePatientId == incomingId,
                    cancellationToken);

            if (existingPatient != null)
            {
                Console.WriteLine("DUPLICATE: Patient already exists.");

                return Ok(new
                {
                    success = true,
                    message = "Patient already exists."
                });
            }

            Console.WriteLine("NEW PATIENT: Starting database insert.");

            // 2. Create patient
            var newPatient = new Patient
            {
                SourcePatientId = incomingId,
                FirstName = requestDto.Patient.FirstName,
                LastName = requestDto.Patient.LastName,
                DateOfBirth = requestDto.Patient.DateOfBirth,
                Gender = requestDto.Patient.Gender,
                Address = requestDto.Patient.Address,
                PhoneNumber = requestDto.Patient.PhoneNumber
            };

            // 3. Find existing doctor
            Doctor? doctor = null;

            if (!string.IsNullOrWhiteSpace(requestDto.Patient.DoctorExternalId))
            {
                doctor = await _context.Doctors
                    .FirstOrDefaultAsync(
                        d => d.ExternalDoctorId == requestDto.Patient.DoctorExternalId,
                        cancellationToken);

                if (doctor == null)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = $"Doctor {requestDto.Patient.DoctorExternalId} was not found."
                    });
                }
            }

            // 4. Map patient class
            var patientClass = requestDto.Patient.PatientClass switch
            {
                "InPatient" => PatientClass.InPatient,
                "OutPatient" => PatientClass.OutPatient,
                "Emergency" => PatientClass.Emergency,
                "Preadmit" => PatientClass.Preadmit,
                _ => throw new ArgumentException(
                    $"Unsupported patient class: {requestDto.Patient.PatientClass}")
            };

            // 5. Create patient visit
            var visit = new PatientVisit
            {
                Patient = newPatient,
                Doctor = doctor,
                PatientClass = patientClass,
                AssignedLocation = requestDto.Patient.AssignedLocation,
                VisitNumber = requestDto.Patient.VisitNumber,
                VisitDate = DateTime.UtcNow,
                Status = VisitStatus.Admitted
            };

            // 6. Save patient and visit together
            await using var transaction =
                await _context.Database.BeginTransactionAsync(cancellationToken);

            try
            {
                _context.Patients.Add(newPatient);
                _context.PatientVisits.Add(visit);

                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }

            Console.WriteLine("PATIENT AND VISIT INSERT COMPLETED.");

            return Ok(new
            {
                success = true,
                message = "Patient and visit saved successfully.",
                sourcePatientId = incomingId,
                visitNumber = requestDto.Patient.VisitNumber
            });
        }

        [HttpPost("register/from-hl7")]
        public async Task<IActionResult> RegisterPatientFromHl7(
    [FromBody] IntegrationRequestDto requestDto,
    CancellationToken cancellationToken)
        {
            if (requestDto.Patient == null ||
                string.IsNullOrWhiteSpace(requestDto.Patient.SourcePatientId))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Patient ID is required."
                });
            }

            var incomingId = requestDto.Patient.SourcePatientId.Trim();

            Console.WriteLine($"ADT^A04 Incoming ID: [{incomingId}]");

            // 1. Find existing patient
            var patient = await _context.Patients
                .FirstOrDefaultAsync(
                    p => p.SourcePatientId == incomingId,
                    cancellationToken);

            // 2. Create patient only if it doesn't exist
            if (patient == null)
            {
                patient = new Patient
                {
                    SourcePatientId = incomingId,
                    FirstName = requestDto.Patient.FirstName,
                    LastName = requestDto.Patient.LastName,
                    DateOfBirth = requestDto.Patient.DateOfBirth,
                    Gender = requestDto.Patient.Gender,
                    Address = requestDto.Patient.Address,
                    PhoneNumber = requestDto.Patient.PhoneNumber
                };

                _context.Patients.Add(patient);

                Console.WriteLine("NEW PATIENT: Patient will be created.");
            }
            else
            {
                Console.WriteLine("EXISTING PATIENT: Reusing existing patient.");
                return Ok(new
                {
                    success = true,
                    message = "Patient already exists."
                });
            }

            // 3. Find existing doctor
            Doctor? doctor = null;

            if (!string.IsNullOrWhiteSpace(requestDto.Patient.DoctorExternalId))
            {
                doctor = await _context.Doctors
                    .FirstOrDefaultAsync(
                        d => d.ExternalDoctorId ==
                             requestDto.Patient.DoctorExternalId,
                        cancellationToken);

                if (doctor == null)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = $"Doctor {requestDto.Patient.DoctorExternalId} was not found."
                    });
                }
            }

            // 4. Map patient class
            var patientClass = requestDto.Patient.PatientClass switch
            {
                "OutPatient" => PatientClass.OutPatient,
                "Emergency" => PatientClass.Emergency,

                _ => throw new ArgumentException(
                    $"Unsupported patient class for ADT^A04: {requestDto.Patient.PatientClass}")
            };

            // 5. Validate visit number
            if (string.IsNullOrWhiteSpace(requestDto.Patient.VisitNumber))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Visit number is required."
                });
            }

            var visitNumber = requestDto.Patient.VisitNumber.Trim();

            var existingVisit = await _context.PatientVisits
                .AnyAsync(
                    v => v.VisitNumber == visitNumber,
                    cancellationToken);

            if (existingVisit)
            {
                return BadRequest(new
                {
                    success = false,
                    message = $"Visit {visitNumber} already exists."
                });
            }

            // 6. Create patient visit
            var visit = new PatientVisit
            {
                Patient = patient,
                Doctor = doctor,
                PatientClass = patientClass,
                AssignedLocation = requestDto.Patient.AssignedLocation,
                VisitNumber = visitNumber,
                VisitDate = DateTime.UtcNow,
                Status = VisitStatus.Registered
            };

            // 7. Save patient and visit together
            await using var transaction =
                await _context.Database.BeginTransactionAsync(cancellationToken);

            try
            {
                _context.PatientVisits.Add(visit);

                await _context.SaveChangesAsync(cancellationToken);

                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }

            Console.WriteLine("ADT^A04 PATIENT REGISTRATION COMPLETED.");

            return Ok(new
            {
                success = true,
                message = "Patient registration completed successfully.",
                sourcePatientId = incomingId,
                visitNumber = visitNumber,
                patientClass = requestDto.Patient.PatientClass
            });
        }
    }
}