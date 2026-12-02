namespace MDMS.Domain.Entities;

public sealed class Bill
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerId { get; set; }
    public User Customer { get; set; } = null!;
    public Guid MeterId { get; set; }
    public Meter Meter { get; set; } = null!;
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public decimal Amount { get; set; }
    public DateOnly DueDate { get; set; }
    public BillStatus Status { get; set; } = BillStatus.Pending;
    public ICollection<BillDay> Days { get; set; } = new List<BillDay>();
}

public sealed class BillDay
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BillId { get; set; }
    public Bill Bill { get; set; } = null!;
    public DateOnly Day { get; set; }
    public decimal ConsumptionKwh { get; set; }
    public decimal Cost { get; set; }
}
