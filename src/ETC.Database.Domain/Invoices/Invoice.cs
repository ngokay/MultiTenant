namespace ETC.Database.Domain.Invoices;

public class Invoice
{
    /// <summary>Khóa chính UUIDv7, kết hợp IssueDate.</summary>
    public Guid Id { get; set; }
    /// <summary>Đơn vị phát hành.</summary>
    public Guid TenantId { get; set; }
    /// <summary>FK bảng InvoiceSeries.</summary>
    public int SeriesId { get; set; }
    /// <summary>Số chứng từ điện tử do SequenceService cấp.</summary>
    public long? InvoiceNo { get; set; }
    /// <summary>Ngày lập, khóa phân vùng, không được sửa sau khi tạo.</summary>
    public DateTime IssueDate { get; set; }
    /// <summary>Khóa chống tạo trùng, duy nhất theo tenant.</summary>
    public string IdempotencyKey { get; set; } = null!;
    /// <summary>Mã giao dịch của đối tác.</summary>
    public string? PartnerRef { get; set; }
    /// <summary>Số đơn hàng.</summary>
    public string? OrderNumber { get; set; }
    /// <summary>Tên tổ chức thu / người bán.</summary>
    public string SellerName { get; set; } = null!;
    /// <summary>Mã số thuế người bán.</summary>
    public string SellerTaxCode { get; set; } = null!;
    /// <summary>Địa chỉ người bán.</summary>
    public string SellerAddress { get; set; } = null!;
    public string? SellerPhone { get; set; }
    public string? SellerEmail { get; set; }
    public string? SellerBankAccount { get; set; }
    public string? SellerBankName { get; set; }
    /// <summary>Đơn vị phát hành, bắt buộc đối với biên lai.</summary>
    public string? IssuerName { get; set; }
    public string? IssuerTaxCode { get; set; }
    public string? IssuerAddress { get; set; }
    /// <summary>Mã số thuế người mua / người nộp.</summary>
    public string? BuyerTaxCode { get; set; }
    /// <summary>Tên người mua / người nộp.</summary>
    public string? BuyerName { get; set; }
    /// <summary>Tổng tiền thanh toán.</summary>
    public decimal TotalAmount { get; set; }
    /// <summary>Tiền thuế.</summary>
    public decimal? VatAmount { get; set; }
    public string CurrencyCode { get; set; } = "VND";
    /// <summary>Tenant bên nhận ủy nhiệm đã lập và ký.</summary>
    public Guid? DelegateeTenantId { get; set; }
    /// <summary>CTĐT gốc bị điều chỉnh / thay thế.</summary>
    public Guid? RelatedInvoiceId { get; set; }
    /// <summary>1: Thay thế, 2: Điều chỉnh.</summary>
    public int? RelationType { get; set; }
    /// <summary>1: Đã tiếp nhận; 2: Đang ký; 3: Đã ký; 4: Ký lỗi.</summary>
    public int SignStatus { get; set; } = 1;
    /// <summary>1: Chưa gửi; 2: Đã gửi; 3: CQT chấp nhận / cấp mã; 4: CQT từ chối; 5: Gửi lỗi.</summary>
    public int SendTaxStatus { get; set; } = 1;
    /// <summary>1: Gốc; 2: Điều chỉnh; 3: Thay thế; 4: Bị điều chỉnh; 5: Bị thay thế.</summary>
    public int InvoiceStatus { get; set; } = 1;
    /// <summary>Mã của cơ quan thuế.</summary>
    public string? CqtCode { get; set; }
    /// <summary>Serial chứng thư đã sử dụng để ký.</summary>
    public string? SignedCertSerial { get; set; }
    /// <summary>Đường dẫn XML đã ký trên MinIO.</summary>
    public string? XmlPath { get; set; }
    /// <summary>SHA-256 của XML đã ký.</summary>
    public string? XmlHash { get; set; }
    /// <summary>Mã tra cứu.</summary>
    public string LookupCode { get; set; } = null!;
    public string CreatedBy { get; set; } = null!;
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public string? UpdatedBy { get; set; }
    public DateTime? UpdatedDate { get; set; }
    public ICollection<InvoiceDetail> Details { get; set; } = new List<InvoiceDetail>();
}
