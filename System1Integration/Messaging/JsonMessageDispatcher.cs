using System1Integration.Dto;
using System1Integration.Services;

namespace System1Integration.Messaging;

public class JsonMessageDispatcher
{
    private readonly JsonMessageRouter _router;
    private readonly PatientIntegrationService _patientService;
    private readonly OrderIntegrationService _orderService;

    public JsonMessageDispatcher(
        JsonMessageRouter router,
        PatientIntegrationService patientService,
        OrderIntegrationService orderService)
    {
        _router = router;
        _patientService = patientService;
        _orderService = orderService;
    }

    public async Task<(bool Success, string Message)> DispatchAsync(
        string json,
        CancellationToken cancellationToken = default)
    {
        var message = _router.Deserialize(json);

        switch (message)
        {
            case AdmitPatientMessageDto admit:
                return await _patientService.AdmitPatientAsync(
                    admit, cancellationToken);

            case TransferPatientMessageDto transfer:
                return await _patientService.TransferPatientAsync(
                    transfer, cancellationToken);

            case DischargePatientMessageDto discharge:
                return await _patientService.DischargePatientAsync(
                    discharge, cancellationToken);

            case IntegrationRequestDto registration:
                return await _patientService.RegisterPatientAsync(
                    registration, cancellationToken);

            case ChangePatientClassMessageDto changeClass:

                return changeClass.MessageType switch
                {
                    "ADT^A06" =>
                        await _patientService.ChangePatientClassToInpatientAsync(
                            changeClass, cancellationToken),

                    "ADT^A07" =>
                        await _patientService.ChangePatientClassToOutpatientAsync(
                            changeClass, cancellationToken),

                    _ => (false, "Unsupported change patient class message type.")
                };

            case UpdatePatientMessageDto update:
                return await _patientService.UpdatePatientAsync(
                    update, cancellationToken);

            case CancelVisitMessageDto cancelVisit:
                return cancelVisit.MessageType switch
                {
                    "ADT^A11" =>
                        await _patientService.CancelAdmissionAsync(
                            cancelVisit, cancellationToken),

                    "ADT^A12" =>
                        await _patientService.CancelTransferAsync(
                            cancelVisit, cancellationToken),

                    "ADT^A13" =>
                        await _patientService.CancelDischargeAsync(
                            cancelVisit, cancellationToken),

                    _ => (false, "Unsupported cancellation message type.")
                };

            case OrderIntegrationMessageDto order:
                return await _orderService.ProcessOrderAsync(
                    order, cancellationToken);

            default:
                return (false, "Unsupported message type.");
        }
    }
}