using Microsoft.EntityFrameworkCore;
using OrganicOption.Application.Common;
using OrganicOption.Common.Contracts;
using OrganicOption.Domain.Enums;
using OrganicOption.Shared.Mediator;

namespace OrganicOption.Application.ApplicationLogic.RiderLogic;

public class RiderMonthlyPerformanceModel
{
    public int Year { get; set; }
    public int Month { get; set; }
    public int CompletedDeliveries { get; set; }
    public int FailedDeliveries { get; set; }
    public decimal Earnings { get; set; }
    public double DistanceKm { get; set; }
}

/// <summary>Monthly completed deliveries and earnings for the last 12 months (R10, legacy RiderRepository.GetRiderPerformance).</summary>
public class GetMyRiderPerformanceQuery : IRequest<IReadOnlyList<RiderMonthlyPerformanceModel>>
{
    public int Months { get; set; } = 12;

    public class Handler : IRequestHandler<GetMyRiderPerformanceQuery, IReadOnlyList<RiderMonthlyPerformanceModel>>
    {
        private readonly ICoreService _service;
        public Handler(ICoreService service) => _service = service;

        public async Task<IReadOnlyList<RiderMonthlyPerformanceModel>> Handle(GetMyRiderPerformanceQuery request, CancellationToken cancellationToken)
        {
            var rider = await _service.GetMyRiderAsync(cancellationToken, requireApproved: false);
            var now = DateTimeOffset.UtcNow;
            var since = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero).AddMonths(-(Math.Clamp(request.Months, 1, 24) - 1));

            var rows = await _service.Context.Deliveries.AsNoTracking()
                .Where(d => d.RiderId == rider.Id && d.AssignedAt >= since
                            && (d.Status == DeliveryStatus.Delivered || d.Status == DeliveryStatus.Failed))
                .GroupBy(d => new { d.AssignedAt.Year, d.AssignedAt.Month })
                .Select(g => new RiderMonthlyPerformanceModel
                {
                    Year = g.Key.Year,
                    Month = g.Key.Month,
                    CompletedDeliveries = g.Count(d => d.Status == DeliveryStatus.Delivered),
                    FailedDeliveries = g.Count(d => d.Status == DeliveryStatus.Failed),
                    Earnings = g.Where(d => d.Status == DeliveryStatus.Delivered).Sum(d => d.RiderEarning),
                    DistanceKm = g.Where(d => d.Status == DeliveryStatus.Delivered).Sum(d => d.DistanceKm)
                })
                .ToListAsync(cancellationToken);

            return rows.OrderBy(r => r.Year).ThenBy(r => r.Month).ToList();
        }
    }
}
