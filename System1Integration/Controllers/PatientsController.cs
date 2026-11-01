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
                    Address = patient.Address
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
                        status = requestMessage.Status,
                        middlewareResponse = middlewareResult
                    });
                }

                return Ok(new
                {
                    message = "Patient registered successfully.",
                    messageId,
                    sourcePatientId,
                    status = requestMessage.Status,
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
                    status = requestMessage.Status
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
     [FromBody] PatientPayloadDto patient)
        {
            if (patient == null ||
                string.IsNullOrWhiteSpace(patient.SourcePatientId))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Patient ID is required."
                });
            }

            var incomingId = patient.SourcePatientId.Trim();

            Console.WriteLine($"Incoming ID: [{incomingId}]");

         
            // Check whether the patient already exists.
            var existingPatient = await _context.Patients
                .AnyAsync(p =>
                    p.SourcePatientId.Equals(patient.SourcePatientId));

            if (existingPatient)
            {
                Console.WriteLine("DUPLICATE: Patient was NOT inserted.");

                return Ok(new
                {
                    success = true,
                    message = "Patient already exists."
                });
            }

            Console.WriteLine("NEW PATIENT: Starting database insert.");

            var newPatient = new Patient
            {
                SourcePatientId = incomingId,
                FirstName = patient.FirstName,
                LastName = patient.LastName,
                DateOfBirth = patient.DateOfBirth,
                Gender = patient.Gender,
                Address = patient.Address,
                PhoneNumber = patient.PhoneNumber
            };

            _context.Patients.Add(newPatient);
            await _context.SaveChangesAsync();

            Console.WriteLine("INSERT COMPLETED.");

            return Ok(new
            {
                success = true,
                message = "Patient saved successfully."
            });
        }
    }
}