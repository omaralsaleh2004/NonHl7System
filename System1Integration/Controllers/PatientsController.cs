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
                    Message = "Patient Admited successfully."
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
                if (middlewareResult.Status != MessageStatus.Completed)
                {
                    return StatusCode(502, new ResponseMessageDto
                    {
                        MessageId = messageId,
                        MessageType = "ADT^A02",
                        Status = MessageStatus.Failed,
                        Message = middlewareResult.Message
                            ?? "Patient transfer failed."
                    });
                }

                // 9. Return success.
                return Ok(new ResponseMessageDto
                {
                    MessageId = messageId,
                    MessageType = "ADT^A02",
                    Status = MessageStatus.Completed,
                    Message = "Patient transferred successfully."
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
                if (middlewareResult.Status != MessageStatus.Completed)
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
                    Message = "Patient information updated successfully."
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
                if (middlewareResult.Status != MessageStatus.Completed)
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
                    Message = "Patient discharge cancelled successfully."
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
                if (middlewareResult.Status != MessageStatus.Completed)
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
                    Message = "Patient discharged successfully."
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
                if (middlewareResult.Status != MessageStatus.Completed)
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
                    Message = "Patient class changed successfully."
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
                if (middlewareResult.Status != MessageStatus.Completed)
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
                    Message = "Admission cancelled successfully."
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
                if (middlewareResult.Status != MessageStatus.Completed)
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
                    Message = "Patient class changed successfully."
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
                if (middlewareResult.Status != MessageStatus.Completed)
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
                    Message = "Transfer cancelled successfully."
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
                [FromBody] AdmitPatientMessageDto requestDto,
                CancellationToken cancellationToken)
        {
            // 1. Validate request
            if (requestDto?.Payload?.Admission == null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Admission data is required."
                });
            }

            var admission = requestDto.Payload.Admission;

            if (string.IsNullOrWhiteSpace(admission.SourcePatientId))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Patient ID is required."
                });
            }

            if (string.IsNullOrWhiteSpace(admission.VisitNumber))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Visit number is required."
                });
            }

            var incomingId = admission.SourcePatientId.Trim();
            var visitNumber = admission.VisitNumber.Trim();

            Console.WriteLine($"Incoming Patient ID: [{incomingId}]");
            Console.WriteLine($"Incoming Visit Number: [{visitNumber}]");

            // 2. Find existing patient
            var existingPatient = await _context.Patients
                .FirstOrDefaultAsync(
                    p => p.SourcePatientId == incomingId,
                    cancellationToken);

            if (existingPatient == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Patient does not exist. Register the patient first."
                });
            }

            // 3. Find existing visit
            var existingVisit = await _context.PatientVisits
                .Include(v => v.Patient)
                .FirstOrDefaultAsync(
                    v => v.VisitNumber == visitNumber,
                    cancellationToken);

            if (existingVisit == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Visit does not exist. Register the visit first."
                });
            }

            // 4. Verify that this visit belongs to the incoming patient
            if (existingVisit.Patient.SourcePatientId != incomingId)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "This visit does not belong to the specified patient."
                });
            }

            // 5. Only Registered visits can be admitted
            if (existingVisit.Status != VisitStatus.Registered)
            {
                return BadRequest(new
                {
                    success = false,
                    message = $"Cannot admit this visit. Current status: {existingVisit.Status}."
                });
            }

            // 6. Find existing doctor
            Doctor? doctor = null;

            if (!string.IsNullOrWhiteSpace(admission.DoctorExternalId))
            {
                doctor = await _context.Doctors
                    .FirstOrDefaultAsync(
                        d => d.ExternalDoctorId == admission.DoctorExternalId,
                        cancellationToken);

                if (doctor == null)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = $"Doctor {admission.DoctorExternalId} was not found."
                    });
                }
            }

            // 7. Update visit information
            existingVisit.Doctor = doctor;

            existingVisit.PatientClass = admission.PatientClass;

            existingVisit.AssignedLocation = admission.DepartmentCode;

            existingVisit.VisitDate = admission.AdmissionDate;

            existingVisit.Status = VisitStatus.Admitted;

            // 8. Save changes
            await _context.SaveChangesAsync(cancellationToken);

            Console.WriteLine("PATIENT VISIT UPDATED SUCCESSFULLY.");
            Console.WriteLine($"Visit Number: [{visitNumber}]");
            Console.WriteLine($"New Status: [{existingVisit.Status}]");

            return Ok(new
            {
                success = true,
                message = "Patient visit admitted successfully.",
                sourcePatientId = incomingId,
                visitNumber = visitNumber,
                previousStatus = VisitStatus.Registered.ToString(),
                currentStatus = existingVisit.Status.ToString()
            });
        }

        [HttpPost("change-class/from-hl7")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> ChangePatientClassFromHl7(
    [FromBody] ChangePatientClassMessageDto request,
    CancellationToken cancellationToken)
        {
            if (request == null || request.Payload == null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Invalid request payload."
                });
            }

            var payload = request.Payload;

            if (string.IsNullOrWhiteSpace(payload.MessageId))
                return BadRequest(new { success = false, message = "Message ID is required." });

            if (string.IsNullOrWhiteSpace(payload.SourcePatientId))
                return BadRequest(new { success = false, message = "Patient ID is required." });

            if (string.IsNullOrWhiteSpace(payload.VisitNumber))
                return BadRequest(new { success = false, message = "Visit number is required." });

            var patient = await _context.Patients.FirstOrDefaultAsync(
                p => p.SourcePatientId == payload.SourcePatientId,
                cancellationToken);

            if (patient == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = $"Patient with ID {payload.SourcePatientId} was not found."
                });
            }

            var visit = await _context.PatientVisits.FirstOrDefaultAsync(
                v => v.VisitNumber == payload.VisitNumber,
                cancellationToken);

            if (visit == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = $"Visit {payload.VisitNumber} was not found."
                });
            }

            if (visit.PatientId != patient.PatientId)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "This visit does not belong to the specified patient."
                });
            }

            if (visit.Status != VisitStatus.Registered)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Only registered visits can be changed to inpatient."
                });
            }

            if (visit.PatientClass != PatientClass.OutPatient)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Only outpatient visits can be changed to inpatient."
                });
            }

            if (payload.NewLocation == null ||
                string.IsNullOrWhiteSpace(payload.NewLocation.DepartmentCode) ||
                string.IsNullOrWhiteSpace(payload.NewLocation.RoomNumber) ||
                string.IsNullOrWhiteSpace(payload.NewLocation.BedNumber))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "A complete inpatient location is required."
                });
            }

            visit.PatientClass = PatientClass.InPatient;
            visit.Status = VisitStatus.Admitted;

            visit.AssignedLocation = string.Join("^",
                payload.NewLocation.DepartmentCode,
                payload.NewLocation.RoomNumber,
                payload.NewLocation.BedNumber);

            await _context.SaveChangesAsync(cancellationToken);

            return Ok(new
            {
                success = true,
                message = "Patient class successfully changed to inpatient.",
                messageId = payload.MessageId,
                sourcePatientId = payload.SourcePatientId,
                visitNumber = payload.VisitNumber,
                patientClass = visit.PatientClass.ToString(),
                status = visit.Status.ToString(),
                assignedLocation = visit.AssignedLocation
            });
        }


        [HttpPost("cancel-transfer/from-hl7")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> CancelTransferFromHl7(
            [FromBody] CancelVisitMessageDto request,
            CancellationToken cancellationToken)
        {
            if (request == null || request.Payload == null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Invalid request payload."
                });
            }

            var payload = request.Payload;

            if (string.IsNullOrWhiteSpace(payload.MessageId))
                return BadRequest(new { success = false, message = "Message ID is required." });

            if (string.IsNullOrWhiteSpace(payload.SourcePatientId))
                return BadRequest(new { success = false, message = "Patient ID is required." });

            if (string.IsNullOrWhiteSpace(payload.VisitNumber))
                return BadRequest(new { success = false, message = "Visit number is required." });

            var patient = await _context.Patients.FirstOrDefaultAsync(
                p => p.SourcePatientId == payload.SourcePatientId,
                cancellationToken);

            if (patient == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = $"Patient with ID {payload.SourcePatientId} was not found."
                });
            }

            var visit = await _context.PatientVisits.FirstOrDefaultAsync(
                v => v.VisitNumber == payload.VisitNumber,
                cancellationToken);

            if (visit == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = $"Visit {payload.VisitNumber} was not found."
                });
            }

            if (visit.PatientId != patient.PatientId)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "This visit does not belong to the specified patient."
                });
            }

            var transfer = await _context.PatientTransfers
                .Where(t => t.PatientVisitId == visit.PatientVisitId && !t.IsCancelled)
                .OrderByDescending(t => t.TransferDate)
                .ThenByDescending(t => t.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (transfer == null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "No active transfer was found to cancel."
                });
            }

            if (visit.AssignedLocation != transfer.NewLocation)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "The patient's current location does not match the transfer destination."
                });
            }

            // Restore the previous location.
            visit.AssignedLocation = transfer.PreviousLocation;

            // Mark this transfer as cancelled.
            transfer.IsCancelled = true;

            await _context.SaveChangesAsync(cancellationToken);

            return Ok(new
            {
                success = true,
                message = "Transfer cancelled successfully.",
                messageId = payload.MessageId,
                sourcePatientId = payload.SourcePatientId,
                visitNumber = payload.VisitNumber,
                assignedLocation = visit.AssignedLocation
            });
        }


        [HttpPost("cancel-discharge/from-hl7")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> CancelDischargeFromHl7(
    [FromBody] CancelVisitMessageDto request,
    CancellationToken cancellationToken)
        {
            if (request == null || request.Payload == null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Invalid request payload."
                });
            }

            var payload = request.Payload;

            if (string.IsNullOrWhiteSpace(payload.MessageId))
                return BadRequest(new { success = false, message = "Message ID is required." });

            if (string.IsNullOrWhiteSpace(payload.SourcePatientId))
                return BadRequest(new { success = false, message = "Patient ID is required." });

            if (string.IsNullOrWhiteSpace(payload.VisitNumber))
                return BadRequest(new { success = false, message = "Visit number is required." });

            var patient = await _context.Patients.FirstOrDefaultAsync(
                p => p.SourcePatientId == payload.SourcePatientId,
                cancellationToken);

            if (patient == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = $"Patient with ID {payload.SourcePatientId} was not found."
                });
            }

            var visit = await _context.PatientVisits.FirstOrDefaultAsync(
              v => v.PatientId == patient.PatientId &&
                v.VisitNumber == payload.VisitNumber,
                  cancellationToken);

            if (visit == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = $"Visit {payload.VisitNumber} was not found for this patient."
                });
            }

            if (visit.PatientClass != PatientClass.InPatient)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Only inpatient visits can have their discharge cancelled."
                });
            }

            if (visit.Status != VisitStatus.Discharged)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Only discharged visits can have their discharge cancelled."
                });
            }

            // Restore the visit status.
            visit.Status = VisitStatus.Admitted;

            await _context.SaveChangesAsync(cancellationToken);

            return Ok(new
            {
                success = true,
                message = "Discharge cancelled successfully.",
                messageId = payload.MessageId,
                sourcePatientId = payload.SourcePatientId,
                visitNumber = payload.VisitNumber,
                patientClass = visit.PatientClass.ToString(),
                status = visit.Status.ToString()
            });
        }

        [HttpPost("change-class-to-outpatient/from-hl7")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> ChangePatientClassToOutpatientFromHl7(
            [FromBody] ChangePatientClassMessageDto request,
            CancellationToken cancellationToken)
        {
            if (request == null || request.Payload == null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Invalid request payload."
                });
            }

            var payload = request.Payload;

            if (string.IsNullOrWhiteSpace(payload.MessageId))
                return BadRequest(new { success = false, message = "Message ID is required." });

            if (string.IsNullOrWhiteSpace(payload.SourcePatientId))
                return BadRequest(new { success = false, message = "Patient ID is required." });

            if (string.IsNullOrWhiteSpace(payload.VisitNumber))
                return BadRequest(new { success = false, message = "Visit number is required." });

            var patient = await _context.Patients.FirstOrDefaultAsync(
                p => p.SourcePatientId == payload.SourcePatientId,
                cancellationToken);

            if (patient == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = $"Patient with ID {payload.SourcePatientId} was not found."
                });
            }

            var visit = await _context.PatientVisits
             .FirstOrDefaultAsync(
               v => v.PatientId == patient.PatientId &&
                  v.VisitNumber == request.Payload.VisitNumber,
                     cancellationToken);

            if (visit == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = $"Visit {payload.VisitNumber} was not found."
                });
            }

            if (visit.PatientId != patient.PatientId)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "This visit does not belong to the specified patient."
                });
            }

            if (visit.Status != VisitStatus.Admitted)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Only admitted visits can be changed to outpatient."
                });
            }

            if (visit.PatientClass != PatientClass.InPatient)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Only inpatient visits can be changed to outpatient."
                });
            }

            if (payload.NewLocation == null ||
                string.IsNullOrWhiteSpace(payload.NewLocation.DepartmentCode) ||
                string.IsNullOrWhiteSpace(payload.NewLocation.RoomNumber) ||
                string.IsNullOrWhiteSpace(payload.NewLocation.BedNumber))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "A complete outpatient location is required."
                });
            }

            visit.PatientClass = PatientClass.OutPatient;
            visit.Status = VisitStatus.Registered;

            visit.AssignedLocation = string.Join("^",
                payload.NewLocation.DepartmentCode,
                payload.NewLocation.RoomNumber,
                payload.NewLocation.BedNumber);

            await _context.SaveChangesAsync(cancellationToken);

            return Ok(new
            {
                success = true,
                message = "Patient class successfully changed to outpatient.",
                messageId = payload.MessageId,
                sourcePatientId = payload.SourcePatientId,
                visitNumber = payload.VisitNumber,
                patientClass = visit.PatientClass.ToString(),
                status = visit.Status.ToString(),
                assignedLocation = visit.AssignedLocation
            });
        }


        [HttpPost("update/from-hl7")]
        public async Task<IActionResult> UpdatePatientFromHl7(
            [FromBody] UpdatePatientMessageDto request,
            CancellationToken cancellationToken)
        {
            Console.WriteLine("Received ADT^A08 from Middleware.");

            if (request?.Payload == null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Patient update payload is required."
                });
            }

            var payload = request.Payload;

            // 1. Validate patient ID.
            if (string.IsNullOrWhiteSpace(payload.SourcePatientId))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Patient ID is required."
                });
            }

            // 2. Find existing patient.
            var patient = await _context.Patients
                .FirstOrDefaultAsync(
                    p => p.SourcePatientId == payload.SourcePatientId,
                    cancellationToken);

            if (patient == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = $"Patient with ID {payload.SourcePatientId} was not found."
                });
            }

            // 3. Check that at least one field was provided.
            bool hasUpdates =
                !string.IsNullOrWhiteSpace(payload.FirstName) ||
                !string.IsNullOrWhiteSpace(payload.LastName) ||
                payload.DateOfBirth != default ||
                !string.IsNullOrWhiteSpace(payload.Gender) ||
                !string.IsNullOrWhiteSpace(payload.PhoneNumber) ||
                !string.IsNullOrWhiteSpace(payload.Address);

            if (!hasUpdates)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "At least one patient demographic field must be provided."
                });
            }

            // 4. Update only supplied fields.
            if (!string.IsNullOrWhiteSpace(payload.FirstName))
                patient.FirstName = payload.FirstName;

            if (!string.IsNullOrWhiteSpace(payload.LastName))
                patient.LastName = payload.LastName;

            if (payload.DateOfBirth != default)
                patient.DateOfBirth = DateOnly.FromDateTime(payload.DateOfBirth);

            if (!string.IsNullOrWhiteSpace(payload.Gender))
            {
                if (payload.Gender is not ("Male" or "Female" or "Unknown"))
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Invalid gender value."
                    });
                }

                patient.Gender = payload.Gender;
            }

            if (!string.IsNullOrWhiteSpace(payload.PhoneNumber))
                patient.PhoneNumber = payload.PhoneNumber;

            if (!string.IsNullOrWhiteSpace(payload.Address))
                patient.Address = payload.Address;

            // 5. Save changes.
            await _context.SaveChangesAsync(cancellationToken);

            return Ok(new
            {
                success = true,
                message = "Patient information updated successfully.",
                messageId = payload.MessageId,
                sourcePatientId = payload.SourcePatientId,
                patient = new
                {
                    patient.FirstName,
                    patient.LastName,
                    patient.DateOfBirth,
                    patient.Gender,
                    patient.PhoneNumber,
                    patient.Address
                }
            });
        }

        [HttpPost("cancel-admission/from-hl7")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> CancelAdmissionFromHl7(
            [FromBody] CancelVisitMessageDto request,
            CancellationToken cancellationToken)
        {
            // 1. Validate request.
            if (request == null || request.Payload == null)
                return BadRequest(new
                {
                    success = false,
                    message = "Invalid cancellation request."
                });

            var payload = request.Payload;

            if (request.MessageType != "ADT^A11")
                return BadRequest(new
                {
                    success = false,
                    message = "Invalid message type."
                });

            if (string.IsNullOrWhiteSpace(payload.MessageId))
                return BadRequest(new
                {
                    success = false,
                    message = "Message ID is required."
                });

            if (string.IsNullOrWhiteSpace(payload.SourcePatientId))
                return BadRequest(new
                {
                    success = false,
                    message = "Patient ID is required."
                });

            if (string.IsNullOrWhiteSpace(payload.VisitNumber))
                return BadRequest(new
                {
                    success = false,
                    message = "Visit number is required."
                });

            // 2. Find patient.
            var patient = await _context.Patients
                .FirstOrDefaultAsync(
                    p => p.SourcePatientId == payload.SourcePatientId,
                    cancellationToken);

            if (patient == null)
                return NotFound(new
                {
                    success = false,
                    message = "Patient was not found."
                });

            // 3. Find existing visit.
            var visit = await _context.PatientVisits
                .FirstOrDefaultAsync(
                    v => v.PatientId == patient.PatientId &&
                         v.VisitNumber == payload.VisitNumber,
                    cancellationToken);

            if (visit == null)
                return NotFound(new
                {
                    success = false,
                    message = "Visit was not found."
                });

            // 4. Verify current visit state.
            if (visit.PatientClass != PatientClass.InPatient ||
                visit.Status != VisitStatus.Admitted)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Only admitted visits can have their admission cancelled."
                });
            }

            // 5. Reverse admission.
            visit.PatientClass = PatientClass.OutPatient;
            visit.Status = VisitStatus.Registered;

            // 6. Save changes.
            await _context.SaveChangesAsync(cancellationToken);

            // 7. Return result to Middleware.
            return Ok(new
            {
                success = true,
                message = "Admission cancelled successfully.",
                messageId = payload.MessageId,
                sourcePatientId = payload.SourcePatientId,
                visitNumber = payload.VisitNumber,
                patientClass = visit.PatientClass,
                status = visit.Status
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

        [HttpPost("transfer/from-hl7")]
        public async Task<IActionResult> TransferPatientFromHl7(
    [FromBody] TransferPatientMessageDto requestDto,
    CancellationToken cancellationToken)
        {
            // 1. Validate payload
            if (requestDto.Payload == null ||
                string.IsNullOrWhiteSpace(requestDto.Payload.SourcePatientId))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Patient ID is required."
                });
            }

            var incomingId = requestDto.Payload.SourcePatientId.Trim();

            Console.WriteLine($"ADT^A02 Incoming ID: [{incomingId}]");

            // 2. Find existing patient
            var patient = await _context.Patients
                .FirstOrDefaultAsync(
                    p => p.SourcePatientId == incomingId,
                    cancellationToken);

            if (patient == null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = $"Patient {incomingId} was not found."
                });
            }

            // 3. Validate visit number
            if (string.IsNullOrWhiteSpace(requestDto.Payload.VisitNumber))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Visit number is required."
                });
            }

            var visitNumber = requestDto.Payload.VisitNumber.Trim();

            // 4. Find existing patient visit
            var visit = await _context.PatientVisits
                .FirstOrDefaultAsync(
                    v => v.VisitNumber == visitNumber,
                    cancellationToken);

            if (visit == null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = $"Visit {visitNumber} was not found."
                });
            }

            // 5. Verify visit belongs to this patient
            if (visit.PatientId != patient.PatientId)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "This visit does not belong to the specified patient."
                });
            }

            // 6. Check visit status
            if (visit.Status != VisitStatus.Admitted)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Only admitted patients can be transferred."
                });
            }

            // 7. Validate new location
            var location = requestDto.Payload.NewLocation;

            if (location == null ||
                string.IsNullOrWhiteSpace(location.DepartmentCode) ||
                string.IsNullOrWhiteSpace(location.RoomNumber) ||
                string.IsNullOrWhiteSpace(location.BedNumber))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Complete new location information is required."
                });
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
                return BadRequest(new
                {
                    success = false,
                    message = "Patient is already assigned to this location."
                });
            }

            // 9. Validate transfer date
            if (requestDto.Payload.TransferDate == default)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Transfer date is required."
                });
            }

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

            return Ok(new
            {
                success = true,
                message = "Patient transfer completed successfully.",
                sourcePatientId = incomingId,
                visitNumber = visitNumber,
                previousLocation = previousLocation,
                newLocation = newLocation,
                transferDate = requestDto.Payload.TransferDate,
                status = visit.Status.ToString()
            });
        }


        [HttpPost("discharge/from-hl7")]
        public async Task<IActionResult> DischargePatientFromHl7(
            [FromBody] DischargePatientMessageDto requestDto,
            CancellationToken cancellationToken)
        {
            // 1. Validate payload
            if (requestDto.Payload == null ||
                string.IsNullOrWhiteSpace(requestDto.Payload.SourcePatientId))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Patient ID is required."
                });
            }

            var incomingId = requestDto.Payload.SourcePatientId.Trim();

            Console.WriteLine($"ADT^A03 Incoming ID: [{incomingId}]");

            // 2. Find existing patient
            var patient = await _context.Patients
                .FirstOrDefaultAsync(
                    p => p.SourcePatientId == incomingId,
                    cancellationToken);

            if (patient == null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = $"Patient {incomingId} was not found."
                });
            }

            // 3. Validate visit number
            if (string.IsNullOrWhiteSpace(requestDto.Payload.VisitNumber))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Visit number is required."
                });
            }

            var visitNumber = requestDto.Payload.VisitNumber.Trim();

            // 4. Find existing patient visit
            var visit = await _context.PatientVisits
                .FirstOrDefaultAsync(
                    v => v.VisitNumber == visitNumber,
                    cancellationToken);

            if (visit == null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = $"Visit {visitNumber} was not found."
                });
            }

            // 5. Verify visit belongs to this patient
            if (visit.PatientId != patient.PatientId)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "This visit does not belong to the specified patient."
                });
            }

            // 6. Check visit status
            if (visit.Status != VisitStatus.Admitted)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Only admitted visits can be discharged."
                });
            }

            // 7. Check patient class
            if (visit.PatientClass != PatientClass.InPatient)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Only inpatient visits can be discharged using ADT^A03."
                });
            }

            // 8. Validate discharge date
            if (requestDto.Payload.DischargeDate == default)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Discharge date is required."
                });
            }

            // 9. Update visit and save
            await using var transaction =
                await _context.Database.BeginTransactionAsync(cancellationToken);

            try
            {
                visit.Status = VisitStatus.Discharged;

                // If your PatientVisit model has a DischargeDate property:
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

            return Ok(new
            {
                success = true,
                message = "Patient discharge completed successfully.",
                sourcePatientId = incomingId,
                visitNumber = visitNumber,
                dischargeDate = requestDto.Payload.DischargeDate,
                patientClass = visit.PatientClass.ToString(),
                status = visit.Status.ToString()
            });
        }


    }
}