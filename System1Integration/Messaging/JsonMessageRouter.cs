
using System.Text.Json;
using System.Text.Json.Serialization;
using System1Integration.Dto;

namespace System1Integration.Messaging;

public class JsonMessageRouter
{
    private readonly JsonSerializerOptions _options = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(
            JsonSerializerDefaults.Web);

        options.Converters.Add(new JsonStringEnumConverter());

        return options;
    }

    public object Deserialize(string json)
    {
        var envelope =
            JsonSerializer.Deserialize<JsonMessageEnvelopeDto>(
                json, _options);

        if (envelope == null ||
            string.IsNullOrWhiteSpace(envelope.MessageType))
        {
            throw new InvalidOperationException(
                "Invalid JSON message or missing MessageType.");
        }

        return envelope.MessageType switch
        {
            "ADT^A01" =>
                DeserializeMessage<AdmitPatientMessageDto>(json),

            "ADT^A02" =>
                DeserializeMessage<TransferPatientMessageDto>(json),

            "ADT^A03" =>
                DeserializeMessage<DischargePatientMessageDto>(json),

            "ADT^A04" =>
                DeserializeMessage<IntegrationRequestDto>(json),

            "ADT^A06" =>
                DeserializeMessage<ChangePatientClassMessageDto>(json),

            "ADT^A07" =>
                DeserializeMessage<ChangePatientClassMessageDto>(json),

            "ADT^A08" =>
                DeserializeMessage<UpdatePatientMessageDto>(json),

            "ADT^A11" =>
                DeserializeMessage<CancelVisitMessageDto>(json),

            "ADT^A12" =>
                DeserializeMessage<CancelVisitMessageDto>(json),

            "ADT^A13" =>
                DeserializeMessage<CancelVisitMessageDto>(json),

            "ORM^O01" =>
                DeserializeMessage<OrderIntegrationMessageDto>(json),

            _ => throw new NotSupportedException(
                $"Unsupported message type: {envelope.MessageType}")
        };
    }

    private T DeserializeMessage<T>(string json)
    {
        return JsonSerializer.Deserialize<T>(json, _options)
            ?? throw new InvalidOperationException(
                $"Could not deserialize message into {typeof(T).Name}.");
    }
}
