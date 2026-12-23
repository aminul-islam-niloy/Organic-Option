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
            // Bangladesh months; a month without deliveries is there with zeros, so the chart has no holes.
            var today = BangladeshTime.Today;
            var months = Math.Clamp(request.Months, 1, 24);
            var first = new DateOnly(today.Year, today.Month, 1).AddMonths(1 - months);
            var since = BangladeshTime.StartOf(first);
            var rows = await _service.Context.Deliveries.AsNoTracking()
                .Where(d => d.RiderId == rider.Id && d.AssignedAt >= since
                            && (d.Status == DeliveryStatus.Delivered || d.Status == DeliveryStatus.Failed))
                .Select(d => new { d.AssignedAt, d.Status, d.RiderEarning, d.DistanceKm })
                .ToListAsync(cancellationToken);
            var byMonth = rows.ToLookup(d => { var day = BangladeshTime.DayOf(d.AssignedAt); return new DateOnly(day.Year, day.Month, 1); });

            return Enumerable.Range(0, months).Select(n => first.AddMonths(n)).Select(month =>
            {
                var delivered = byMonth[month].Where(d => d.Status == DeliveryStatus.Delivered).ToList();
                return new RiderMonthlyPerformanceModel
                {
                    Year = month.Year, Month = month.Month, CompletedDeliveries = delivered.Count,
                    FailedDeliveries = byMonth[month].Count() - delivered.Count,
                    Earnings = delivered.Sum(d => d.RiderEarning), DistanceKm = delivered.Sum(d => d.DistanceKm)
                };
            }).ToList();
        }
    }
}
