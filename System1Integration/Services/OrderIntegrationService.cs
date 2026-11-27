
using Microsoft.EntityFrameworkCore;
using System1Integration.Data;
using System1Integration.Dto;
using System1Integration.Model;

namespace System1Integration.Services;

public class OrderIntegrationService
{
    private readonly DataContext _context;

    public OrderIntegrationService(DataContext context)
    {
        _context = context;
    }

    public async Task<(bool Success, string Message)> ProcessOrderAsync(
        OrderIntegrationMessageDto request,
        CancellationToken cancellationToken = default)
    {
        if (request?.Payload?.Order == null)
            return (false, "Order data is required.");

        var payload = request.Payload.Order;

        if (string.IsNullOrWhiteSpace(payload.SourceOrderId))
            return (false, "Source order ID is required.");

        if (request.MessageType != "ORM^O01" ||
            request.Payload.MessageType != "ORM^O01")
        {
            return (false, "Invalid ORM message type.");
        }

        var orderControl = payload.OrderControl?.Trim().ToUpperInvariant();

        return orderControl switch
        {
            "NW" => await CreateOrderAsync(payload, cancellationToken),

            "CA" => await CancelOrderAsync(
                payload.SourceOrderId, cancellationToken),

            "DC" => await DiscontinueOrderAsync(
                payload.SourceOrderId, cancellationToken),

            "XO" => await ChangeOrderAsync(payload, cancellationToken),

            _ => (false,
                $"Unsupported order control: {payload.OrderControl}")
        };
    }

    // NW - Create Order
    public async Task<(bool Success, string Message)> CreateOrderAsync(
        OrderPayloadDto payload,
        CancellationToken cancellationToken = default)
    {
        if (!ValidateCommonOrderData(payload, out var error))
            return (false, error);

        var existingOrder = await _context.Orders
            .AnyAsync(
                o => o.SourceOrderId == payload.SourceOrderId,
                cancellationToken);

        if (existingOrder)
            return (false, "An order with this source order ID already exists.");

        // Find the visit using BOTH visit number and patient source ID.
        var visit = await _context.PatientVisits
            .Include(v => v.Patient)
            .FirstOrDefaultAsync(
                v => v.VisitNumber == payload.VisitNumber &&
                     v.Patient.SourcePatientId == payload.PatientSourceId,
                cancellationToken);

        if (visit == null)
        {
            return (false,
                $"No visit with number '{payload.VisitNumber}' was found " +
                $"for patient '{payload.PatientSourceId}'.");
        }

        Doctor? doctor = null;

        if (!string.IsNullOrWhiteSpace(payload.OrderingDoctorExternalId))
        {
            doctor = await _context.Doctors
                .FirstOrDefaultAsync(
                    d => d.ExternalDoctorId == payload.OrderingDoctorExternalId,
                    cancellationToken);

            if (doctor == null)
                return (false,
                    $"Doctor {payload.OrderingDoctorExternalId} was not found.");
        }

        var order = new Order
        {
            SourceOrderId = payload.SourceOrderId.Trim(),
            PatientVisitId = visit.PatientVisitId,
            OrderingDoctorId = doctor?.DoctorId,
            OrderDate = payload.OrderDate,
            Priority = payload.Priority,
            Status = OrderStatus.New,

            OrderDetails = payload.OrderDetails.Select(detail =>
                new OrderDetail
                {
                    TestCode = detail.TestCode.Trim(),
                    TestName = detail.TestName.Trim(),
                    Instructions = detail.Instructions
                }).ToList()
        };

        _context.Orders.Add(order);

        await _context.SaveChangesAsync(cancellationToken);

        return (true, "Order created successfully.");
    }

    // CA - Cancel Order
    public async Task<(bool Success, string Message)> CancelOrderAsync(
        string sourceOrderId,
        CancellationToken cancellationToken = default)
    {
        var order = await _context.Orders
            .FirstOrDefaultAsync(
                o => o.SourceOrderId == sourceOrderId,
                cancellationToken);

        if (order == null)
            return (false, "Order was not found.");

        if (order.Status is OrderStatus.Completed
            or OrderStatus.Cancelled
            or OrderStatus.Discontinued)
        {
            return (false,
                $"Cannot cancel an order with status {order.Status}.");
        }

        order.Status = OrderStatus.Cancelled;

        await _context.SaveChangesAsync(cancellationToken);

        return (true, "Order cancelled successfully.");
    }

    // DC - Discontinue Order
    public async Task<(bool Success, string Message)> DiscontinueOrderAsync(
        string sourceOrderId,
        CancellationToken cancellationToken = default)
    {
        var order = await _context.Orders
            .FirstOrDefaultAsync(
                o => o.SourceOrderId == sourceOrderId,
                cancellationToken);

        if (order == null)
            return (false, "Order was not found.");

        if (order.Status is OrderStatus.Completed
            or OrderStatus.Cancelled
            or OrderStatus.Discontinued)
        {
            return (false,
                $"Cannot discontinue an order with status {order.Status}.");
        }

        order.Status = OrderStatus.Discontinued;

        await _context.SaveChangesAsync(cancellationToken);

        return (true, "Order discontinued successfully.");
    }

    // XO - Change Order
    public async Task<(bool Success, string Message)> ChangeOrderAsync(
        OrderPayloadDto payload,
        CancellationToken cancellationToken = default)
    {
        if (!ValidateCommonOrderData(payload, out var error))
            return (false, error);

        var order = await _context.Orders
            .Include(o => o.OrderDetails)
            .Include(o => o.PatientVisit)
                .ThenInclude(v => v.Patient)
            .FirstOrDefaultAsync(
                o => o.SourceOrderId == payload.SourceOrderId,
                cancellationToken);

        if (order == null)
            return (false, "Order was not found.");

        if (order.Status is OrderStatus.Completed
            or OrderStatus.Cancelled
            or OrderStatus.Discontinued)
        {
            return (false,
                $"Cannot change an order with status {order.Status}.");
        }

        // An existing order cannot be moved to another patient or visit.
        if (order.PatientVisit.VisitNumber != payload.VisitNumber ||
            order.PatientVisit.Patient.SourcePatientId != payload.PatientSourceId)
        {
            return (false,
                "The patient and visit cannot be changed for an existing order.");
        }

        Doctor? doctor = null;

        if (!string.IsNullOrWhiteSpace(payload.OrderingDoctorExternalId))
        {
            doctor = await _context.Doctors
                .FirstOrDefaultAsync(
                    d => d.ExternalDoctorId == payload.OrderingDoctorExternalId,
                    cancellationToken);

            if (doctor == null)
                return (false,
                    $"Doctor {payload.OrderingDoctorExternalId} was not found.");
        }

        order.OrderingDoctorId = doctor?.DoctorId;
        order.OrderDate = payload.OrderDate;
        order.Priority = payload.Priority;

        // Replace the existing order details.
        _context.OrderDetails.RemoveRange(order.OrderDetails);

        order.OrderDetails = payload.OrderDetails.Select(detail =>
            new OrderDetail
            {
                TestCode = detail.TestCode.Trim(),
                TestName = detail.TestName.Trim(),
                Instructions = detail.Instructions
            }).ToList();

        await _context.SaveChangesAsync(cancellationToken);

        return (true, "Order updated successfully.");
    }

    // Common validation
    private static bool ValidateCommonOrderData(
        OrderPayloadDto? payload,
        out string error)
    {
        error = string.Empty;

        if (payload == null)
        {
            error = "Order data is required.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(payload.SourceOrderId))
        {
            error = "Source order ID is required.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(payload.PatientSourceId))
        {
            error = "Patient ID is required.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(payload.VisitNumber))
        {
            error = "Visit number is required.";
            return false;
        }

        if (payload.OrderDate == default)
        {
            error = "Order date is required.";
            return false;
        }

        if (payload.Priority is not (
            OrderPriority.Routine or
            OrderPriority.Urgent or
            OrderPriority.Stat))
        {
            error = "Invalid order priority.";
            return false;
        }

        if (payload.OrderDetails == null ||
            payload.OrderDetails.Count == 0)
        {
            error = "At least one order detail is required.";
            return false;
        }

        foreach (var detail in payload.OrderDetails)
        {
            if (string.IsNullOrWhiteSpace(detail.TestCode))
            {
                error = "Test code is required.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(detail.TestName))
            {
                error = "Test name is required.";
                return false;
            }
        }

        return true;
    }
}
