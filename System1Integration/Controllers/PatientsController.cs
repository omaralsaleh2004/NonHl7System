using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Net.Http.Json;
using System.Text.Json;
using System1Integration.Data;
using System1Integration.Dto;
using System1Integration.Model;
using System1Integration.Services;

namespace System1Integration.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class PatientsController : ControllerBase
    {
        private readonly DataContext _context;
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private readonly PatientIntegrationService _patientIntegrationService;

        public PatientsController(
            DataContext context,
            IConfiguration configuration,
             IHttpClientFactory httpClient, PatientIntegrationService patientIntegrationService)
        {
            _context = context;
            _configuration = configuration;
            _httpClient = httpClient.CreateClient("Middleware");
            _patientIntegrationService = patientIntegrationService;
        }


        [HttpPost("admit")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> AdmitPatient(
      [FromBody] AdmissionDto admissionDto,
      CancellationToken cancellationToken)
        {
            var messageId = Guid.NewGuid().ToString();

            var integrationUrl =
                _configuration["IntegrationMiddleware:Url"]!;

            // 1. Create integration request.
            var integrationRequest = new AdmitPatientPayloadDto
            {
                MessageId = messageId,
                Admission = new AdmissionDto
                {
                    SourcePatientId = admissionDto.SourcePatientId,
                    AdmissionDate = admissionDto.AdmissionDate,
                    PatientClass = admissionDto.PatientClass,
                    DepartmentCode = admissionDto.DepartmentCode,
                    RoomNumber = admissionDto.RoomNumber,
                    BedNumber = admissionDto.BedNumber,
                    DoctorExternalId = admissionDto.DoctorExternalId,
                    AdmissionReason = admissionDto.AdmissionReason,
                    VisitNumber = admissionDto.VisitNumber

                }
            };

            // 2. Create generic integration envelope.
            var integrationMessage = new AdmitPatientMessageDto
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
                if (middlewareResult.Status != MessageStatus.Completed &&
                     middlewareResult.Status != MessageStatus.Pending)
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
                    Status = middlewareResult.Status == MessageStatus.Completed ? MessageStatus.Completed : MessageStatus.Pending,
                    Message = middlewareResult.Message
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
                if (middlewareResult.Status != MessageStatus.Pending &&
                 middlewareResult.Status != MessageStatus.Completed)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A04",
                        Status = MessageStatus.Failed,
                        Message = middlewareResult.Message ??
                            "Message publishing failed."
                    });
                }

                // 9. Return success response.
                return Ok(new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A04",
                    Status = middlewareResult.Status == MessageStatus.Pending
                      ? MessageStatus.Pending
                     : MessageStatus.Completed,
                    Message = middlewareResult.Message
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


        [HttpPost("transfer")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> TransferPatient(
            [FromBody] TransferPatientPayloadDto transferDto,
            CancellationToken cancellationToken)
        {
            // 1. Generate a new MessageId.
            var messageId = Guid.NewGuid().ToString();

            var integrationUrl =
                _configuration["IntegrationMiddleware:Url"]!;

            // 2. Create integration request.
            // Replace the MessageId received from the request body.
            var integrationRequest = new TransferPatientPayloadDto
            {
                MessageId = messageId,
                SourcePatientId = transferDto.SourcePatientId,
                VisitNumber = transferDto.VisitNumber,
                TransferDate = transferDto.TransferDate,
                NewLocation = new TransferLocationDto
                {
                    DepartmentCode = transferDto.NewLocation.DepartmentCode,
                    RoomNumber = transferDto.NewLocation.RoomNumber,
                    BedNumber = transferDto.NewLocation.BedNumber
                }
            };

            // 3. Create generic integration envelope.
            var integrationMessage = new TransferPatientMessageDto
            {
                MessageType = "ADT^A02",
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

                var responseBody = await response.Content.ReadAsStringAsync(
                    cancellationToken);

                Console.WriteLine("Response for System1: " + responseBody);

                var middlewareResult =
                    JsonSerializer.Deserialize<ResponseMessageDto>(
                        responseBody,
                        new JsonSerializerOptions(JsonSerializerDefaults.Web));

                // 5. Check whether Middleware returned a response.
                if (middlewareResult == null)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A02",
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
                        MessageType = "ADT^A02",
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
                        MessageType = "ADT^A02",
                        Status = MessageStatus.Failed,
                        Message = "Middleware returned an invalid message ID."
                    });
                }

                // 8. Check processing status.
                if (middlewareResult.Status != MessageStatus.Completed &&
                    middlewareResult.Status != MessageStatus.Pending)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A02",
                        Status = MessageStatus.Failed,
                        Message = middlewareResult.Message
                    });
                }

                // 9. Return success.
                return Ok(new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A02",
                    Status = MessageStatus.Completed,
                    Message = middlewareResult.Message
                });
            }
            catch (HttpRequestException)
            {
                return StatusCode(502, new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A02",
                    Status = MessageStatus.Failed,
                    Message = "Could not connect to integration middleware."
                });
            }
            catch (JsonException)
            {
                return StatusCode(502, new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A02",
                    Status = MessageStatus.Failed,
                    Message = "Middleware returned an invalid JSON response."
                });
            }
        }

        [HttpPost("update")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> UpdatePatient(
    [FromBody] UpdatePatientPayloadDto updateDto,
    CancellationToken cancellationToken)
        {
            // 1. Generate a new MessageId
            var messageId = Guid.NewGuid().ToString();

            var integrationUrl =
                _configuration["IntegrationMiddleware:Url"]!;

            // 2. Create integration request
            var integrationRequest = new UpdatePatientPayloadDto
            {
                MessageId = messageId,
                SourcePatientId = updateDto.SourcePatientId,
                FirstName = updateDto.FirstName,
                LastName = updateDto.LastName,
                DateOfBirth = updateDto.DateOfBirth,
                Gender = updateDto.Gender,
                PhoneNumber = updateDto.PhoneNumber,
                Address = updateDto.Address
            };

            // 3. Create generic integration envelope
            var integrationMessage = new UpdatePatientMessageDto
            {
                MessageType = "ADT^A08",
                Payload = integrationRequest
            };

            try
            {
                // 4. Send JSON to Middleware
                var endpoint =
                    $"{integrationUrl.TrimEnd('/')}/api/Integration/json";

                var response = await _httpClient.PostAsJsonAsync(
                    endpoint,
                    integrationMessage,
                    cancellationToken);

                var responseBody = await response.Content.ReadAsStringAsync(
                    cancellationToken);

                Console.WriteLine("Response for System1: " + responseBody);

                var middlewareResult =
                    JsonSerializer.Deserialize<ResponseMessageDto>(
                        responseBody,
                        new JsonSerializerOptions(JsonSerializerDefaults.Web));

                // 5. Check whether Middleware returned a response
                if (middlewareResult == null)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A08",
                        Status = MessageStatus.Failed,
                        Message = "Middleware returned an empty response."
                    });
                }

                // 6. Check HTTP response
                if (!response.IsSuccessStatusCode)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A08",
                        Status = MessageStatus.Failed,
                        Message = middlewareResult.Message
                    });
                }

                // 7. Validate response MessageId
                if (middlewareResult.MessageId != messageId)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A08",
                        Status = MessageStatus.Failed,
                        Message = "Middleware returned an invalid message ID."
                    });
                }

                // 8. Check processing status
                if (middlewareResult.Status != MessageStatus.Completed && middlewareResult.Status != MessageStatus.Pending)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A08",
                        Status = MessageStatus.Failed,
                        Message = middlewareResult.Message
                            ?? "Patient update failed."
                    });
                }

                // 9. Return success
                return Ok(new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A08",
                    Status = MessageStatus.Completed,
                    Message = middlewareResult.Message
                });
            }
            catch (HttpRequestException)
            {
                return StatusCode(502, new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A08",
                    Status = MessageStatus.Failed,
                    Message = "Could not connect to integration middleware."
                });
            }
            catch (JsonException)
            {
                return StatusCode(502, new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A08",
                    Status = MessageStatus.Failed,
                    Message = "Middleware returned an invalid JSON response."
                });
            }
        }



        [HttpPost("cancel-discharge")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> CancelDischarge(
            [FromBody] CancelVisitPayloadDto cancelDto,
            CancellationToken cancellationToken)
        {
            // 1. Generate a new MessageId
            var messageId = Guid.NewGuid().ToString();

            var integrationUrl =
                _configuration["IntegrationMiddleware:Url"]!;

            // 2. Create integration request
            var integrationRequest = new CancelVisitPayloadDto
            {
                MessageId = messageId,
                SourcePatientId = cancelDto.SourcePatientId,
                VisitNumber = cancelDto.VisitNumber,
                CancelDate = cancelDto.CancelDate
            };

            // 3. Create generic integration envelope
            var integrationMessage = new CancelVisitMessageDto
            {
                MessageType = "ADT^A13",
                Payload = integrationRequest
            };

            try
            {
                // 4. Send JSON to Middleware
                var endpoint =
                    $"{integrationUrl.TrimEnd('/')}/api/Integration/json";

                var response = await _httpClient.PostAsJsonAsync(
                    endpoint,
                    integrationMessage,
                    cancellationToken);

                var responseBody = await response.Content.ReadAsStringAsync(
                    cancellationToken);

                Console.WriteLine("Response for System1: " + responseBody);

                var middlewareResult =
                    JsonSerializer.Deserialize<ResponseMessageDto>(
                        responseBody,
                        new JsonSerializerOptions(JsonSerializerDefaults.Web));

                // 5. Check whether Middleware returned a response
                if (middlewareResult == null)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A13",
                        Status = MessageStatus.Failed,
                        Message = "Middleware returned an empty response."
                    });
                }

                // 6. Check HTTP response
                if (!response.IsSuccessStatusCode)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A13",
                        Status = MessageStatus.Failed,
                        Message = middlewareResult.Message
                    });
                }

                // 7. Validate response MessageId
                if (middlewareResult.MessageId != messageId)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A13",
                        Status = MessageStatus.Failed,
                        Message = "Middleware returned an invalid message ID."
                    });
                }

                // 8. Check processing status
                if (middlewareResult.Status != MessageStatus.Completed && middlewareResult.Status != MessageStatus.Pending)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A13",
                        Status = MessageStatus.Failed,
                        Message = middlewareResult.Message
                            ?? "Discharge cancellation failed."
                    });
                }

                // 9. Return success
                return Ok(new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A13",
                    Status = MessageStatus.Completed,
                    Message = middlewareResult.Message
                });
            }
            catch (HttpRequestException)
            {
                return StatusCode(502, new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A13",
                    Status = MessageStatus.Failed,
                    Message = "Could not connect to integration middleware."
                });
            }
            catch (JsonException)
            {
                return StatusCode(502, new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A13",
                    Status = MessageStatus.Failed,
                    Message = "Middleware returned an invalid JSON response."
                });
            }
        }


        [HttpPost("discharge")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> DischargePatient(
    [FromBody] DischargePatientPayloadDto dischargeDto,
    CancellationToken cancellationToken)
        {
            // 1. Generate a new MessageId.
            var messageId = Guid.NewGuid().ToString();

            var integrationUrl =
                _configuration["IntegrationMiddleware:Url"]!;

            // 2. Create integration request.
            // Replace the MessageId received from the request body.
            var integrationRequest = new DischargePatientPayloadDto
            {
                MessageId = messageId,
                SourcePatientId = dischargeDto.SourcePatientId,
                VisitNumber = dischargeDto.VisitNumber,
                DischargeDate = dischargeDto.DischargeDate
            };

            // 3. Create generic integration envelope.
            var integrationMessage = new DischargePatientMessageDto
            {
                MessageType = "ADT^A03",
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

                var responseBody = await response.Content.ReadAsStringAsync(
                    cancellationToken);

                Console.WriteLine("Response for System1: " + responseBody);

                var middlewareResult =
                    JsonSerializer.Deserialize<ResponseMessageDto>(
                        responseBody,
                        new JsonSerializerOptions(JsonSerializerDefaults.Web));

                // 5. Check whether Middleware returned a response.
                if (middlewareResult == null)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A03",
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
                        MessageType = "ADT^A03",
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
                        MessageType = "ADT^A03",
                        Status = MessageStatus.Failed,
                        Message = "Middleware returned an invalid message ID."
                    });
                }

                // 8. Check processing status.
                if (middlewareResult.Status != MessageStatus.Completed && middlewareResult.Status != MessageStatus.Pending)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A03",
                        Status = MessageStatus.Failed,
                        Message = middlewareResult.Message
                            ?? "Patient discharge failed."
                    });
                }

                // 9. Return success.
                return Ok(new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A03",
                    Status = MessageStatus.Completed,
                    Message = middlewareResult.Message
                });
            }
            catch (HttpRequestException)
            {
                return StatusCode(502, new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A03",
                    Status = MessageStatus.Failed,
                    Message = "Could not connect to integration middleware."
                });
            }
            catch (JsonException)
            {
                return StatusCode(502, new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A03",
                    Status = MessageStatus.Failed,
                    Message = "Middleware returned an invalid JSON response."
                });
            }
        }


        [HttpPost("change-class")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> ChangePatientClass(
    [FromBody] ChangePatientClassPayloadDto changeDto,
    CancellationToken cancellationToken)
        {
            // 1. Generate a new MessageId.
            var messageId = Guid.NewGuid().ToString();

            var integrationUrl =
                _configuration["IntegrationMiddleware:Url"]!;

            // 2. Create integration request.
            // Replace the MessageId received from the request body.
            var integrationRequest = new ChangePatientClassPayloadDto
            {
                MessageId = messageId,
                SourcePatientId = changeDto.SourcePatientId,
                VisitNumber = changeDto.VisitNumber,
                ChangeDate = changeDto.ChangeDate,
                NewLocation = changeDto.NewLocation
            };

            // 3. Create generic integration envelope.
            var integrationMessage = new ChangePatientClassMessageDto
            {
                MessageType = "ADT^A06",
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

                var responseBody = await response.Content.ReadAsStringAsync(
                    cancellationToken);

                Console.WriteLine("Response for System1: " + responseBody);

                var middlewareResult =
                    JsonSerializer.Deserialize<ResponseMessageDto>(
                        responseBody,
                        new JsonSerializerOptions(JsonSerializerDefaults.Web));

                // 5. Check whether Middleware returned a response.
                if (middlewareResult == null)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A06",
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
                        MessageType = "ADT^A06",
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
                        MessageType = "ADT^A06",
                        Status = MessageStatus.Failed,
                        Message = "Middleware returned an invalid message ID."
                    });
                }

                // 8. Check processing status.
                if (middlewareResult.Status != MessageStatus.Completed && middlewareResult.Status != MessageStatus.Pending)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A06",
                        Status = MessageStatus.Failed,
                        Message = middlewareResult.Message
                            ?? "Patient class change failed."
                    });
                }

                // 9. Return success.
                return Ok(new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A06",
                    Status = MessageStatus.Completed,
                    Message = middlewareResult.Message
                });
            }
            catch (HttpRequestException)
            {
                return StatusCode(502, new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A06",
                    Status = MessageStatus.Failed,
                    Message = "Could not connect to integration middleware."
                });
            }
            catch (JsonException)
            {
                return StatusCode(502, new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A06",
                    Status = MessageStatus.Failed,
                    Message = "Middleware returned an invalid JSON response."
                });
            }
        }

        [HttpPost("cancel-admission")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> CancelAdmission(
    [FromBody] CancelVisitPayloadDto cancelDto,
    CancellationToken cancellationToken)
        {
            // 1. Generate a new MessageId.
            var messageId = Guid.NewGuid().ToString();

            var integrationUrl =
                _configuration["IntegrationMiddleware:Url"]!;

            // 2. Create integration request.
            var integrationRequest = new CancelVisitPayloadDto
            {
                MessageId = messageId,
                SourcePatientId = cancelDto.SourcePatientId,
                VisitNumber = cancelDto.VisitNumber,
                CancelDate = cancelDto.CancelDate
            };

            // 3. Create generic integration envelope.
            var integrationMessage = new CancelVisitMessageDto
            {
                MessageType = "ADT^A11",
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

                var responseBody = await response.Content.ReadAsStringAsync(
                    cancellationToken);

                Console.WriteLine("Response for System1: " + responseBody);

                var middlewareResult =
                    JsonSerializer.Deserialize<ResponseMessageDto>(
                        responseBody,
                        new JsonSerializerOptions(JsonSerializerDefaults.Web));

                // 5. Check whether Middleware returned a response.
                if (middlewareResult == null)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A11",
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
                        MessageType = "ADT^A11",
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
                        MessageType = "ADT^A11",
                        Status = MessageStatus.Failed,
                        Message = "Middleware returned an invalid message ID."
                    });
                }

                // 8. Check processing status.
                if (middlewareResult.Status != MessageStatus.Completed && middlewareResult.Status != MessageStatus.Pending)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A11",
                        Status = MessageStatus.Failed,
                        Message = middlewareResult.Message
                            ?? "Admission cancellation failed."
                    });
                }

                // 9. Return success.
                return Ok(new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A11",
                    Status = MessageStatus.Completed,
                    Message = middlewareResult.Message
                });
            }
            catch (HttpRequestException)
            {
                return StatusCode(502, new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A11",
                    Status = MessageStatus.Failed,
                    Message = "Could not connect to integration middleware."
                });
            }
            catch (JsonException)
            {
                return StatusCode(502, new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A11",
                    Status = MessageStatus.Failed,
                    Message = "Middleware returned an invalid JSON response."
                });
            }
        }


        [HttpPost("change-class-to-outpatient")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> ChangePatientClassToOutpatient(
            [FromBody] ChangePatientClassPayloadDto changeDto,
            CancellationToken cancellationToken)
        {
            // 1. Generate a new MessageId.
            var messageId = Guid.NewGuid().ToString();

            var integrationUrl =
                _configuration["IntegrationMiddleware:Url"]!;

            // 2. Create integration request.
            var integrationRequest = new ChangePatientClassPayloadDto
            {
                MessageId = messageId,
                SourcePatientId = changeDto.SourcePatientId,
                VisitNumber = changeDto.VisitNumber,
                ChangeDate = changeDto.ChangeDate,
                NewLocation = changeDto.NewLocation
            };

            // 3. Create generic integration envelope.
            var integrationMessage = new ChangePatientClassMessageDto
            {
                MessageType = "ADT^A07",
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

                var responseBody = await response.Content.ReadAsStringAsync(
                    cancellationToken);

                Console.WriteLine("Response for System1: " + responseBody);

                var middlewareResult =
                    JsonSerializer.Deserialize<ResponseMessageDto>(
                        responseBody,
                        new JsonSerializerOptions(JsonSerializerDefaults.Web));

                // 5. Check whether Middleware returned a response.
                if (middlewareResult == null)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A07",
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
                        MessageType = "ADT^A07",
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
                        MessageType = "ADT^A07",
                        Status = MessageStatus.Failed,
                        Message = "Middleware returned an invalid message ID."
                    });
                }

                // 8. Check processing status.
                if (middlewareResult.Status != MessageStatus.Completed && middlewareResult.Status != MessageStatus.Pending)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A07",
                        Status = MessageStatus.Failed,
                        Message = middlewareResult.Message
                            ?? "Patient class change failed."
                    });
                }

                // 9. Return success.
                return Ok(new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A07",
                    Status = MessageStatus.Completed,
                    Message = middlewareResult.Message
                });
            }
            catch (HttpRequestException)
            {
                return StatusCode(502, new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A07",
                    Status = MessageStatus.Failed,
                    Message = "Could not connect to integration middleware."
                });
            }
            catch (JsonException)
            {
                return StatusCode(502, new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A07",
                    Status = MessageStatus.Failed,
                    Message = "Middleware returned an invalid JSON response."
                });
            }
        }


        [HttpPost("cancel-transfer")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> CancelTransfer(
    [FromBody] CancelVisitPayloadDto cancelDto,
    CancellationToken cancellationToken)
        {
            // 1. Generate a new MessageId.
            var messageId = Guid.NewGuid().ToString();

            var integrationUrl =
                _configuration["IntegrationMiddleware:Url"]!;

            // 2. Create integration request.
            var integrationRequest = new CancelVisitPayloadDto
            {
                MessageId = messageId,
                SourcePatientId = cancelDto.SourcePatientId,
                VisitNumber = cancelDto.VisitNumber,
                CancelDate = cancelDto.CancelDate
            };

            // 3. Create generic integration envelope.
            var integrationMessage = new CancelVisitMessageDto
            {
                MessageType = "ADT^A12",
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

                var responseBody = await response.Content.ReadAsStringAsync(
                    cancellationToken);

                Console.WriteLine("Response for System1: " + responseBody);

                var middlewareResult =
                    JsonSerializer.Deserialize<ResponseMessageDto>(
                        responseBody,
                        new JsonSerializerOptions(JsonSerializerDefaults.Web));

                // 5. Check whether Middleware returned a response.
                if (middlewareResult == null)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A12",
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
                        MessageType = "ADT^A12",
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
                        MessageType = "ADT^A12",
                        Status = MessageStatus.Failed,
                        Message = "Middleware returned an invalid message ID."
                    });
                }

                // 8. Check processing status.
                if (middlewareResult.Status != MessageStatus.Completed && middlewareResult.Status != MessageStatus.Pending)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A12",
                        Status = MessageStatus.Failed,
                        Message = middlewareResult.Message
                            ?? "Transfer cancellation failed."
                    });
                }

                // 9. Return success.
                return Ok(new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A12",
                    Status = MessageStatus.Completed,
                    Message = middlewareResult.Message
                });
            }
            catch (HttpRequestException)
            {
                return StatusCode(502, new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A12",
                    Status = MessageStatus.Failed,
                    Message = "Could not connect to integration middleware."
                });
            }
            catch (JsonException)
            {
                return StatusCode(502, new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A12",
                    Status = MessageStatus.Failed,
                    Message = "Middleware returned an invalid JSON response."
                });
            }
        }


        [HttpPost("from-hl7")]
        public async Task<IActionResult> ReceivePatientFromHl7(
            [FromBody] AdmitPatientMessageDto requestDto)
        {
            var result = await _patientIntegrationService.AdmitPatientAsync(
                requestDto);

            if (!result.Success)
                return BadRequest(new
                {
                    success = false,
                    message = result.Message
                });

            return Ok(new
            {
                success = true,
                message = result.Message
            });
        }

        [HttpPost("change-class/from-hl7")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> ChangePatientClassFromHl7(
            [FromBody] ChangePatientClassMessageDto request,
            CancellationToken cancellationToken)
        {
            var result =
                await _patientIntegrationService.ChangePatientClassToInpatientAsync(
                    request,
                    cancellationToken);

            if (!result.Success)
            {
                return BadRequest(new
                {
                    success = false,
                    message = result.Message
                });
            }

            return Ok(new
            {
                success = true,
                message = result.Message
            });
        }


        [HttpPost("cancel-transfer/from-hl7")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> CancelTransferFromHl7(
            [FromBody] CancelVisitMessageDto request,
            CancellationToken cancellationToken)
        {
            var result = await _patientIntegrationService.CancelTransferAsync(
                request,
                cancellationToken);

            if (!result.Success)
            {
                return BadRequest(new
                {
                    success = false,
                    message = result.Message
                });
            }

            return Ok(new
            {
                success = true,
                message = result.Message
            });
        }

        [HttpPost("cancel-discharge/from-hl7")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> CancelDischargeFromHl7(
    [FromBody] CancelVisitMessageDto request,
    CancellationToken cancellationToken)
        {
            var result = await _patientIntegrationService.CancelDischargeAsync(
                request,
                cancellationToken);

            if (!result.Success)
            {
                return BadRequest(new
                {
                    success = false,
                    message = result.Message
                });
            }

            return Ok(new
            {
                success = true,
                message = result.Message
            });
        }



        [HttpPost("change-class-to-outpatient/from-hl7")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> ChangePatientClassToOutpatientFromHl7(
            [FromBody] ChangePatientClassMessageDto request,
            CancellationToken cancellationToken)
        {
            var result =
                await _patientIntegrationService.ChangePatientClassToOutpatientAsync(
                    request,
                    cancellationToken);

            if (!result.Success)
            {
                return BadRequest(new
                {
                    success = false,
                    message = result.Message
                });
            }

            return Ok(new
            {
                success = true,
                message = result.Message
            });
        }



        [HttpPost("update/from-hl7")]
        public async Task<IActionResult> UpdatePatientFromHl7(
            [FromBody] UpdatePatientMessageDto request,
            CancellationToken cancellationToken)
        {
            var result = await _patientIntegrationService.UpdatePatientAsync(
                request,
                cancellationToken);

            if (!result.Success)
            {
                return BadRequest(new
                {
                    success = false,
                    message = result.Message
                });
            }

            return Ok(new
            {
                success = true,
                message = result.Message
            });
        }

        [HttpPost("cancel-admission/from-hl7")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> CancelAdmissionFromHl7(
            [FromBody] CancelVisitMessageDto request,
            CancellationToken cancellationToken)
        {
            var result = await _patientIntegrationService.CancelAdmissionAsync(
                request,
                cancellationToken);

            if (!result.Success)
            {
                return BadRequest(new
                {
                    success = false,
                    message = result.Message
                });
            }

            return Ok(new
            {
                success = true,
                message = result.Message
            });
        }

        [HttpPost("register/from-hl7")]
        public async Task<IActionResult> RegisterPatientFromHl7(
    [FromBody] IntegrationRequestDto requestDto,
    CancellationToken cancellationToken)
        {
            var result = await _patientIntegrationService.RegisterPatientAsync(
                requestDto,
                cancellationToken);

            if (!result.Success)
            {
                return BadRequest(new
                {
                    success = false,
                    message = result.Message
                });
            }

            return Ok(new
            {
                success = true,
                message = result.Message
            });
        }


        [HttpPost("transfer/from-hl7")]
        public async Task<IActionResult> TransferPatientFromHl7(
            [FromBody] TransferPatientMessageDto requestDto,
            CancellationToken cancellationToken)
        {
            var result = await _patientIntegrationService.TransferPatientAsync(
                requestDto,
                cancellationToken);

            if (!result.Success)
            {
                return BadRequest(new
                {
                    success = false,
                    message = result.Message
                });
            }

            return Ok(new
            {
                success = true,
                message = result.Message
            });
        }


        [HttpPost("discharge/from-hl7")]
        public async Task<IActionResult> DischargePatientFromHl7(
      [FromBody] DischargePatientMessageDto requestDto,
      CancellationToken cancellationToken)
        {
            var result = await _patientIntegrationService.DischargePatientAsync(
                requestDto,
                cancellationToken);

            if (!result.Success)
            {
                return BadRequest(new
                {
                    success = false,
                    message = result.Message
                });
            }

            return Ok(new
            {
                success = true,
                message = result.Message
            });
        }


    }
}