using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR.Protocol;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System1Integration.Data;
using System1Integration.Dto;
using System1Integration.Model;

namespace System1Integration.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class PatientsController : ControllerBase
    {
        private readonly DataContext _context;

        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        public PatientsController(DataContext context, IConfiguration configuration, HttpClient httpClient)
        {
            _context = context;
            _configuration = configuration;
            _httpClient = httpClient;

        }

        [HttpPost]
        [Consumes("application/json")]
        [Produces("application/json")]
        public async Task<IActionResult> CreatePatient([FromBody] CreatePatientDto patient)
        {
            var integrationUrl = _configuration["IntegrationMiddleware:Url"]!;

            if (string.IsNullOrWhiteSpace(integrationUrl))
            {
                return StatusCode(500, "Integration middleware URL is not configured.");
            }

            var sourcePatientId = Guid.NewGuid().ToString();
            var messageId = Guid.NewGuid().ToString();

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

            var requestMessage = new RequestMessage
            {
                MessageId = messageId,
                PatientIdentifier = sourcePatientId,
                MessageType = "ADT^A01",
                Payload = JsonSerializer.Serialize(integrationRequest),
                Status = MessageStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };

            _context.RequestMessages.Add(requestMessage);

            await _context.SaveChangesAsync();

            try
            {
                integrationUrl = integrationUrl + "/api/Adt/adt-a01";
                var response = await _httpClient.PostAsJsonAsync(integrationUrl, integrationRequest);

                if (!response.IsSuccessStatusCode)
                {
                    requestMessage.Status = MessageStatus.Failed;
                    await _context.SaveChangesAsync();

                    var details =
                    await response.Content.ReadAsStringAsync();

                    return StatusCode(502, new
                    {
                        message = "Integration Soup rejected the request.",
                        messageId,
                        sourcePatientId,
                        details
                    });
                }
                var middlewareResult = await response.Content.ReadFromJsonAsync<JsonElement>();

                Console.WriteLine($"Middleware response: {middlewareResult}");

                var middlewareStatus =
                middlewareResult.GetProperty("status").GetInt32();

                if (middlewareStatus != (int)MessageStatus.Completed)
                {
                    requestMessage.Status = MessageStatus.Failed;
                }

                requestMessage.Status = MessageStatus.Completed;

                var responseMessage = new ResponseMessage
                {
                    MessageId = messageId,
                    Success = middlewareStatus == (int)MessageStatus.Completed,
                    ResponsePayload = middlewareResult.ToString(),
                    Message = middlewareResult.GetProperty("message").ToString()
                };

                requestMessage.RespondedAt = DateTime.Now;
                _context.ResponseMessages.Add(responseMessage);
                await _context.SaveChangesAsync();
                return Accepted(new
                {
                    message = "Request accepted by Integration Soup.",
                    messageId,
                    sourcePatientId,
                    status = requestMessage.Status,
                    middlewareResponse = middlewareResult
                });


            }

            catch (HttpRequestException)
            {
                requestMessage.Status = MessageStatus.Failed;
                await _context.SaveChangesAsync();

                return StatusCode(502, new
                {
                    message = "Could not connect to Integration Soup.",
                    sourcePatientId,
                    status = requestMessage.Status,
                    messageId
                });
            }

        }

    }
}
