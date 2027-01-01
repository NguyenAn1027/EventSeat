using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace EventSeat.Web.Modules.Administration;

public sealed class EventInput
{
    [Required(ErrorMessage = "Nhập tên sự kiện."), StringLength(160, ErrorMessage = "Tên tối đa 160 ký tự.")]
    [Display(Name = "Tên sự kiện")] public string Title { get; set; } = "";
    [Required(ErrorMessage = "Nhập slug."), StringLength(160, ErrorMessage = "Slug tối đa 160 ký tự.")]
    [RegularExpression("^[a-z0-9]+(?:-[a-z0-9]+)*$", ErrorMessage = "Slug chỉ gồm chữ thường không dấu, số và dấu gạch nối.")]
    [Display(Name = "Slug")] public string Slug { get; set; } = "";
    [Required(ErrorMessage = "Nhập mô tả."), StringLength(4000, ErrorMessage = "Mô tả tối đa 4000 ký tự.")]
    [Display(Name = "Mô tả")] public string Description { get; set; } = "";
    [Required(ErrorMessage = "Nhập thể loại."), StringLength(60, ErrorMessage = "Thể loại tối đa 60 ký tự.")]
    [Display(Name = "Thể loại")] public string Category { get; set; } = "";
    [AllowedValues(2, 4, 6, 8, ErrorMessage = "Chọn 2, 4, 6 hoặc 8 ghế.")]
    [Display(Name = "Giới hạn mỗi tài khoản cho một suất diễn")]
    public int SeatLimit { get; set; } = Catalog.Event.DefaultSeatLimit;
}
public sealed class ShowtimeInput
{
    public Guid Id { get; set; }
    [BindNever] public Guid EventId { get; set; }
    [Display(Name = "Địa điểm có sẵn (để trống nếu tạo mới)")] public Guid? VenueId { get; set; }
    [StringLength(160, ErrorMessage = "Tên địa điểm tối đa 160 ký tự.")]
    [Display(Name = "Tên địa điểm mới")] public string? VenueName { get; set; }
    [StringLength(300, ErrorMessage = "Địa chỉ tối đa 300 ký tự.")]
    [Display(Name = "Địa chỉ mới")] public string? VenueAddress { get; set; }
    [Required(ErrorMessage = "Nhập giờ bắt đầu.")]
    [Display(Name = "Bắt đầu (giờ Việt Nam)")] public DateTime? StartsLocal { get; set; }
    [Required(ErrorMessage = "Nhập giờ đóng bán.")]
    [Display(Name = "Đóng bán (giờ Việt Nam)")] public DateTime? SalesCloseLocal { get; set; }
    [Required(ErrorMessage = "Nhập JSON ghế."), StringLength(60000, ErrorMessage = "JSON tối đa 60.000 ký tự.")]
    [Display(Name = "Sơ đồ ghế và giá (JSON)")]
    public string SeatsJson { get; set; } = "";
}
public sealed record SeatInput(string Label, int Row, int Column, decimal Price, Guid? SeatId = null);
public sealed class CatalogRuleException(string message, int status = 400) : Exception(message)
{
    public int Status { get; } = status;
}
