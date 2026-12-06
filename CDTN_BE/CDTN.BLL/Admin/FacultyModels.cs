using System.ComponentModel.DataAnnotations;

namespace CDTN.BLL.Admin;

public sealed record FacultyDto(int Id, string Code, string Name, DateTime CreatedAt, DateTime UpdatedAt);

public class FacultyRequest
{
    [Required(ErrorMessage = "Vui lòng nhập mã khoa.")]
    [MaxLength(30, ErrorMessage = "Mã khoa tối đa 30 ký tự.")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên khoa.")]
    [MaxLength(150, ErrorMessage = "Tên khoa tối đa 150 ký tự.")]
    public string Name { get; set; } = string.Empty;
}

public sealed class CreateFacultyRequest : FacultyRequest;
public sealed class UpdateFacultyRequest : FacultyRequest;
