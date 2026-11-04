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

        [HttpPost]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> CreatePatient(
            [FromBody] CreatePatientDto patient,
            CancellationToken cancellationToken)
        {
            var integrationUrl =
                _configuration["IntegrationMiddleware:Url"];

            if (string.IsNullOrWhiteSpace(integrationUrl))
            {
                return StatusCode(500, new
                {
                    message = "Integration middleware URL is not configured."
                });
            }

            // 1. Generate IDs.
            var sourcePatientId = Guid.NewGuid().ToString();
            var messageId = Guid.NewGuid().ToString();

            // 2. Create integration request.
            var integrationRequest = new IntegrationRequestDto
            {
                MessageId = messageId,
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
                MessageType = "ADT^A01",
                Payload = JsonSerializer.SerializeToElement(integrationRequest)
            };

            // 4. Save request log.
            var requestMessage = new RequestMessage
            {
                MessageId = messageId,
                PatientIdentifier = sourcePatientId,
                MessageType = "ADT^A01",
                Payload = JsonSerializer.Serialize(integrationMessage),
                Status = MessageStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };

            _context.RequestMessages.Add(requestMessage);
            await _context.SaveChangesAsync(cancellationToken);

            try
            {
                // 5. Send to generic middleware endpoint.
                var endpoint =
                    $"{integrationUrl.TrimEnd('/')}/api/Integration/json";

                var response = await _httpClient.PostAsJsonAsync(
                    endpoint,
                    integrationMessage,
                    cancellationToken);

                var responseBody =
                    await response.Content.ReadAsStringAsync(cancellationToken);

                Console.WriteLine("Middleware HTTP Status: " + response.StatusCode);
                Console.WriteLine("Middleware Response Body:");
                Console.WriteLine(responseBody);

                if (!response.IsSuccessStatusCode)
                {
                    requestMessage.Status = MessageStatus.Failed;

                    _context.ResponseMessages.Add(new ResponseMessage
                    {
                        MessageId = messageId,
                        Success = false,
                        ResponsePayload = responseBody,
                        Message = "Middleware rejected the request.",
                        ReceivedAt = DateTime.UtcNow
                    });

                    requestMessage.RespondedAt = DateTime.UtcNow;

                    await _context.SaveChangesAsync(cancellationToken);

                    return StatusCode(502, new
                    {
                        message = "Integration middleware rejected the request.",
                        messageId,
                        sourcePatientId,
                        details = responseBody
                    });
                }

                // 6. Read middleware JSON response.
                using var document = JsonDocument.Parse(responseBody);

                // Clone prevents ObjectDisposedException.
                var middlewareResult = document.RootElement.Clone();

                var success =
                    middlewareResult.TryGetProperty("status", out var statusElement)
                    && statusElement.TryGetInt32(out var status)
                    && status == (int)MessageStatus.Completed;
                
                var middlewareMessage =
                    middlewareResult.TryGetProperty("message", out var messageElement)
                        ? messageElement.GetString()
                        : null;

                // 7. Update request status.
                requestMessage.Status = success
                    ? MessageStatus.Completed
                    : MessageStatus.Failed;

                requestMessage.RespondedAt = DateTime.UtcNow;

                // 8. Save response log.
                var responseMessage = new ResponseMessage
                {
                    MessageId = messageId,
                    Success = success,
                    ResponsePayload = responseBody,
                    Message = middlewareMessage,
                    ReceivedAt = DateTime.UtcNow
                };

                _context.ResponseMessages.Add(responseMessage);

                await _context.SaveChangesAsync(cancellationToken);

                // 9. Return result.
                if (!success)
                {
                    return StatusCode(502, new
                    {
                        message = "Patient registration failed.",
                        messageId,
                        sourcePatientId,
                        status = requestMessage.Status.ToString(),
                        middlewareResponse = middlewareResult
                    });
                }

                return Ok(new
                {
                    message = "Patient registered successfully.",
                    messageId,
                    sourcePatientId,
                    status = requestMessage.Status.ToString(),
                    middlewareResponse = middlewareResult
                });
            }
            catch (HttpRequestException)
            {
                requestMessage.Status = MessageStatus.Failed;
                await _context.SaveChangesAsync(cancellationToken);

                return StatusCode(502, new
                {
                    message = "Could not connect to integration middleware.",
                    messageId,
                    sourcePatientId,
                    status = requestMessage.Status.ToString()
                });
            }
            catch (JsonException)
            {
                requestMessage.Status = MessageStatus.Failed;
                await _context.SaveChangesAsync(cancellationToken);

                return StatusCode(502, new
                {
                    message = "Middleware returned an invalid JSON response.",
                    messageId,
                    sourcePatientId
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
            if (patient.PatientClass != PatientClass.OutPatient &&
                patient.PatientClass != PatientClass.Emergency)
            {
                return BadRequest(new
                {
                    message = "A04 supports only OutPatient or Emergency."
                });
            }

            // Generate IDs.
            var sourcePatientId = Guid.NewGuid().ToString();
            var messageId = Guid.NewGuid().ToString();

            // Create integration request.
            var integrationRequest = new IntegrationRequestDto
            {
                MessageId = messageId,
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

            // Create integration envelope.
            var integrationMessage = new IntegrationMessageDto
            {
                MessageType = "ADT^A04",
                Payload = JsonSerializer.SerializeToElement(integrationRequest)
            };

            // Save request log.
            var requestMessage = new RequestMessage
            {
                MessageId = messageId,
                PatientIdentifier = sourcePatientId,
                MessageType = "ADT^A04",
                Payload = JsonSerializer.Serialize(integrationMessage),
                Status = MessageStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };

            _context.RequestMessages.Add(requestMessage);
            await _context.SaveChangesAsync(cancellationToken);

            try
            {
                // Send to middleware.
                var integrationUrl =
                    _configuration["IntegrationMiddleware:Url"];

                if (string.IsNullOrWhiteSpace(integrationUrl))
                {
                    requestMessage.Status = MessageStatus.Failed;
                    await _context.SaveChangesAsync(cancellationToken);

                    return StatusCode(500, new
                    {
                        message = "Integration middleware URL is not configured."
                    });
                }

                var endpoint =
                    $"{integrationUrl.TrimEnd('/')}/api/Integration/json";

                var response = await _httpClient.PostAsJsonAsync(
                    endpoint,
                    integrationMessage,
                    cancellationToken);

                var responseBody =
                    await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    requestMessage.Status = MessageStatus.Failed;

                    _context.ResponseMessages.Add(new ResponseMessage
                    {
                        MessageId = messageId,
                        Success = false,
                        ResponsePayload = responseBody,
                        Message = "Middleware rejected the request.",
                        ReceivedAt = DateTime.UtcNow
                    });

                    requestMessage.RespondedAt = DateTime.UtcNow;

                    await _context.SaveChangesAsync(cancellationToken);

                    return StatusCode(502, new
                    {
                        message = "Integration middleware rejected the request.",
                        messageId,
                        sourcePatientId,
                        details = responseBody
                    });
                }

                using var document = JsonDocument.Parse(responseBody);

                var middlewareResult = document.RootElement.Clone();

                var success =
                    middlewareResult.TryGetProperty("status", out var statusElement)
                    && statusElement.TryGetInt32(out var status)
                    && status == (int)MessageStatus.Completed;

                var middlewareMessage =
                    middlewareResult.TryGetProperty("message", out var messageElement)
                        ? messageElement.GetString()
                        : null;

                requestMessage.Status = success
                    ? MessageStatus.Completed
                    : MessageStatus.Failed;

                requestMessage.RespondedAt = DateTime.UtcNow;

                _context.ResponseMessages.Add(new ResponseMessage
                {
                    MessageId = messageId,
                    Success = success,
                    ResponsePayload = responseBody,
                    Message = middlewareMessage,
                    ReceivedAt = DateTime.UtcNow
                });

                await _context.SaveChangesAsync(cancellationToken);

                if (!success)
                {
                    return StatusCode(502, new
                    {
                        message = "Patient registration failed.",
                        messageId,
                        sourcePatientId,
                        status = requestMessage.Status.ToString(),
                        middlewareResponse = middlewareResult
                    });
                }

                return Ok(new
                {
                    message = "Patient registered successfully.",
                    messageId,
                    sourcePatientId,
                    status = requestMessage.Status.ToString(),
                    middlewareResponse = middlewareResult
                });
            }
            catch (HttpRequestException)
            {
                requestMessage.Status = MessageStatus.Failed;
                await _context.SaveChangesAsync(cancellationToken);

                return StatusCode(502, new
                {
                    message = "Could not connect to integration middleware.",
                    messageId,
                    sourcePatientId
                });
            }
            catch (JsonException)
            {
                requestMessage.Status = MessageStatus.Failed;
                await _context.SaveChangesAsync(cancellationToken);

                return StatusCode(502, new
                {
                    message = "Middleware returned an invalid JSON response.",
                    messageId,
                    sourcePatientId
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