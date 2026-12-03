namespace ETC.Database.Domain.Invoices;

public class InvoiceDetail
{
    /// <summary>Khóa chính tự tăng.</summary>
    public long Id { get; set; }
    /// <summary>ID hóa đơn.</summary>
    public Guid InvoiceId { get; set; }
    /// <summary>Khóa phân vùng, bằng Invoice.IssueDate.</summary>
    public DateTime IssueDate { get; set; }
    /// <summary>Số thứ tự dòng.</summary>
    public int No { get; set; }
    /// <summary>Mã hàng hóa / loại phí.</summary>
    public string? ItemCode { get; set; }
    /// <summary>Tên hàng hóa, dịch vụ, khoản thu.</summary>
    public string ItemName { get; set; } = null!;
    /// <summary>Đơn vị tính.</summary>
    public string? Unit { get; set; }
    /// <summary>Số lượng.</summary>
    public decimal? Quantity { get; set; }
    /// <summary>Đơn giá.</summary>
    public decimal? UnitPrice { get; set; }
    /// <summary>Thành tiền.</summary>
    public decimal Amount { get; set; }
    /// <summary>Thuế suất: 0%, 5%, 8%, 10%, KCT, KKKNT, KHAC.</summary>
    public string? VatRate { get; set; }
    /// <summary>Tiền thuế.</summary>
    public decimal? VatAmount { get; set; }
    public Invoice Invoice { get; set; } = null!;
}
