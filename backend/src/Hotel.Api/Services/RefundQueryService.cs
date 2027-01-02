using Hotel.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Api.Services;

public class RefundQueryService(HotelDbContext db)
{
    private const int PageSize = 20;

    public async Task<object> GetPageAsync(string? status, int page)
    {
        IQueryable<RefundRequest> query = db.RefundRequest.AsNoTracking();
        if (string.IsNullOrEmpty(status) == false)
        {
            query = query.Where(x => x.Status == status);
        }

        int total = await query.CountAsync();
        List<RefundRequest> requests = await query
            .Include(x => x.Booking)
            .OrderByDescending(x => x.Id)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        return new { total, page, pageSize = PageSize, items = requests.Select(CreateStaffItem) };
    }

    public async Task<object?> GetDetailAsync(long id)
    {
        RefundRequest? request = await db.RefundRequest
            .AsNoTracking()
            .Include(x => x.Booking)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (request == null)
        {
            return null;
        }

        return new { request = CreateStaffItem(request), files = await GetFilesAsync(id) };
    }

    public async Task<List<object>> GetForCustomerAsync(long bookingId, long customerId)
    {
        List<RefundRequest> requests = await db.RefundRequest
            .AsNoTracking()
            .Include(x => x.Booking)
            .Where(x => x.BookingId == bookingId && x.Booking!.UserId == customerId)
            .OrderByDescending(x => x.Id)
            .ToListAsync();

        List<object> result = new List<object>();
        foreach (RefundRequest request in requests)
        {
            result.Add(new
            {
                id = request.Id,
                source = request.Source,
                status = request.Status,
                amount = request.Amount,
                nights = RefundService.ReadNights(request.Nights),
                roomCount = request.RoomCount,
                reason = request.Reason,
                rejectReason = request.RejectReason,
                createdAt = ToUtc(request.CreatedAt),
                decidedAt = ToUtc(request.DecidedAt),
                refundedAt = ToUtc(request.RefundedAt),
                refundMethod = request.RefundMethod,
                files = await GetFilesAsync(request.Id)
            });
        }

        return result;
    }

    public async Task<RefundFile?> GetFileAsync(long fileId, CurrentUser user)
    {
        RefundFile? file = await db.RefundFile.AsNoTracking().FirstOrDefaultAsync(x => x.Id == fileId);
        if (file == null || user.Role != "Customer")
        {
            return file;
        }

        bool isOwner = await db.RefundRequest.AnyAsync(x => x.Id == file.RefundRequestId && x.Booking!.UserId == user.Id);
        return isOwner ? file : null;
    }

    private async Task<List<object>> GetFilesAsync(long requestId)
    {
        var files = await db.RefundFile
            .Where(x => x.RefundRequestId == requestId)
            .OrderBy(x => x.Id)
            .Select(x => new { x.Id, x.FileName, x.ContentType, x.Size })
            .ToListAsync();

        return files.Select(x => (object)new { id = x.Id, fileName = x.FileName, contentType = x.ContentType, size = x.Size }).ToList();
    }

    private static object CreateStaffItem(RefundRequest request)
    {
        Booking booking = request.Booking!;
        return new
        {
            id = request.Id,
            source = request.Source,
            status = request.Status,
            amount = request.Amount,
            nights = RefundService.ReadNights(request.Nights),
            roomCount = request.RoomCount,
            reason = request.Reason,
            bookingId = booking.Id,
            bookingCode = booking.Code,
            customerName = booking.ContactName,
            customerPhone = booking.ContactPhone,
            createdByName = request.CreatedByName,
            createdByRole = request.CreatedByRole,
            createdAt = ToUtc(request.CreatedAt),
            acceptedByName = request.AcceptedByName,
            acceptedAt = ToUtc(request.AcceptedAt),
            submittedByName = request.SubmittedByName,
            submittedByRole = request.SubmittedByRole,
            submittedAt = ToUtc(request.SubmittedAt),
            staffNote = request.StaffNote,
            decidedByName = request.DecidedByName,
            decidedByRole = request.DecidedByRole,
            decidedAt = ToUtc(request.DecidedAt),
            rejectReason = request.RejectReason,
            refundedByName = request.RefundedByName,
            refundedAt = ToUtc(request.RefundedAt),
            refundMethod = request.RefundMethod,
            transactionNo = request.TransactionNo
        };
    }

    private static DateTime? ToUtc(DateTime? value)
    {
        if (value == null)
        {
            return null;
        }

        return DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);
    }
}
