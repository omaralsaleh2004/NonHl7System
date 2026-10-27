using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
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
            var soupUrl = _configuration["IntegrationSoup:Url"];

            if (string.IsNullOrWhiteSpace(soupUrl))
            {
                return StatusCode(500, "Integration soup URL is not configured.");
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
                    Gender = patient.Gender
                }
            };

            var requestMessage = new RequestMessage
            {
                MessageId = messageId,
                PatientIdentifier = sourcePatientId,
                MessageType = "CreatePatient",
                Payload = JsonSerializer.Serialize(integrationRequest),
                Status = "Pending",
                CreatedAt = DateTime.UtcNow
            };

            _context.RequestMessages.Add(requestMessage);

            await _context.SaveChangesAsync();

            try
            {
                var response = await _httpClient.PostAsJsonAsync(soupUrl, integrationRequest);

                if (!response.IsSuccessStatusCode)
                {
                    requestMessage.Status = "Failed";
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

                return Accepted(new
                {
                    message = "Request accepted by Integration Soup.",
                    messageId,
                    sourcePatientId,
                    status = requestMessage.Status
                });


            }

            catch (HttpRequestException)
            {
                requestMessage.Status = "Failed";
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
        [HttpPost("response")]
        public async Task<IActionResult> ReceiveResponse(
            [FromBody] ResponseMessageDto response)
        {

            Console.WriteLine("TEST TEST TEST TEST");
            var request = await _context.RequestMessages
                .FirstOrDefaultAsync(x => x.MessageId == response.MessageId);

            if (request == null)
                return NotFound("Request not found.");

            _context.ResponseMessages.Add(new ResponseMessage
            {
                MessageId = response.MessageId,
                Success = response.Success,
                ResponsePayload = response.ResponsePayload,
                ErrorMessage = response.ErrorMessage
            });

            request.Status = "Reached";
            request.RespondedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            return Ok(new { message = "Response received" });
        }
    }
}
