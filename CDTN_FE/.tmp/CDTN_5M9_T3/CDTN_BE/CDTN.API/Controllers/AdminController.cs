using CDTN.BLL.Admin;
using CDTN.BLL.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CDTN.API.Controllers;

/// <summary>
/// Chức năng của Admin. Quyền kiểm tra ở Backend bằng vai trò trong JWT (ADMIN);
/// BLL không tin dữ liệu từ giao diện. Phản hồi có thể chứa mật khẩu tạm nên cấm cache.
/// </summary>
[ApiController]
[Route("api/admin")]
[Authorize(Roles = "ADMIN")]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminController(IAccountService accounts, IClassService classes, IFacultyService faculties) : ControllerBase
{
    private static ActionResult<ApiResponse<T>> Ok<T>(T data, string? message = null) => new OkObjectResult(ApiResponse<T>.Ok(data, message));
    private static ActionResult<ApiResponse<T>> Created<T>(T data, string? message = null) =>
        new ObjectResult(ApiResponse<T>.Ok(data, message)) { StatusCode = StatusCodes.Status201Created };

    // ---------- Khoa ----------
    [HttpGet("faculties")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<FacultyDto>>>> ListFaculties(CancellationToken ct) =>
        Ok(await faculties.ListAsync(ct));

    [HttpPost("faculties")]
    public async Task<ActionResult<ApiResponse<FacultyDto>>> CreateFaculty(CreateFacultyRequest r, CancellationToken ct) =>
        Created(await faculties.CreateAsync(r, ct), "Đã tạo khoa.");

    [HttpPut("faculties/{id:int}")]
    public async Task<ActionResult<ApiResponse<FacultyDto>>> UpdateFaculty(int id, UpdateFacultyRequest r, CancellationToken ct) =>
        Ok(await faculties.UpdateAsync(id, r, ct), "Đã cập nhật khoa.");

    // ---------- Giảng viên ----------
    [HttpGet("lecturers")]
    public async Task<ActionResult<ApiResponse<PagedResult<LecturerDto>>>> ListLecturers([FromQuery] AccountListQuery q, CancellationToken ct) =>
        Ok(await accounts.ListLecturersAsync(q, ct));

    [HttpGet("lecturers/{id:int}")]
    public async Task<ActionResult<ApiResponse<LecturerDto>>> GetLecturer(int id, CancellationToken ct) =>
        Ok(await accounts.GetLecturerAsync(id, ct));

    [HttpPost("lecturers")]
    public async Task<ActionResult<ApiResponse<CreatedAccountResult<LecturerDto>>>> CreateLecturer(CreateLecturerRequest r, CancellationToken ct) =>
        Created(await accounts.CreateLecturerAsync(r, ct), "Đã tạo tài khoản giảng viên. Hãy chuyển mật khẩu tạm cho giảng viên; mật khẩu chỉ hiển thị một lần.");

    [HttpPut("lecturers/{id:int}")]
    public async Task<ActionResult<ApiResponse<LecturerDto>>> UpdateLecturer(int id, UpdateLecturerRequest r, CancellationToken ct) =>
        Ok(await accounts.UpdateLecturerAsync(id, r, ct), "Đã cập nhật giảng viên.");

    // ---------- Sinh viên ----------
    [HttpGet("students")]
    public async Task<ActionResult<ApiResponse<PagedResult<StudentDto>>>> ListStudents([FromQuery] AccountListQuery q, CancellationToken ct) =>
        Ok(await accounts.ListStudentsAsync(q, ct));

    [HttpGet("students/{id:int}")]
    public async Task<ActionResult<ApiResponse<StudentDto>>> GetStudent(int id, CancellationToken ct) =>
        Ok(await accounts.GetStudentAsync(id, ct));

    [HttpPost("students")]
    public async Task<ActionResult<ApiResponse<CreatedAccountResult<StudentDto>>>> CreateStudent(CreateStudentRequest r, CancellationToken ct) =>
        Created(await accounts.CreateStudentAsync(r, ct), "Đã tạo tài khoản sinh viên. Hãy chuyển mật khẩu tạm cho sinh viên; mật khẩu chỉ hiển thị một lần.");

    [HttpPut("students/{id:int}")]
    public async Task<ActionResult<ApiResponse<StudentDto>>> UpdateStudent(int id, UpdateStudentRequest r, CancellationToken ct) =>
        Ok(await accounts.UpdateStudentAsync(id, r, ct), "Đã cập nhật sinh viên.");

    // ---------- Khóa / đặt lại mật khẩu (giảng viên và sinh viên) ----------
    [HttpPatch("users/{id:int}/status")]
    public async Task<ActionResult<ApiResponse>> SetStatus(int id, SetActiveRequest r, CancellationToken ct)
    {
        await accounts.SetActiveAsync(id, r.IsActive, ct);
        return new OkObjectResult(ApiResponse.Ok(r.IsActive ? "Đã mở khóa tài khoản." : "Đã khóa tài khoản."));
    }

    [HttpPost("users/{id:int}/reset-password")]
    public async Task<ActionResult<ApiResponse<ResetPasswordResult>>> ResetPassword(int id, CancellationToken ct) =>
        Ok(await accounts.ResetPasswordAsync(id, ct), "Đã đặt lại mật khẩu. Mật khẩu tạm chỉ hiển thị một lần.");

    // ---------- Lớp chuyên đề ----------
    [HttpGet("classes")]
    public async Task<ActionResult<ApiResponse<PagedResult<ClassDto>>>> ListClasses([FromQuery] ClassListQuery q, CancellationToken ct) =>
        Ok(await classes.ListAsync(q, ct));

    [HttpGet("classes/{id:int}")]
    public async Task<ActionResult<ApiResponse<ClassDto>>> GetClass(int id, CancellationToken ct) =>
        Ok(await classes.GetAsync(id, ct));

    [HttpPost("classes")]
    public async Task<ActionResult<ApiResponse<ClassDto>>> CreateClass(CreateClassRequest r, CancellationToken ct) =>
        Created(await classes.CreateAsync(r, ct), "Đã tạo lớp chuyên đề.");

    [HttpPut("classes/{id:int}")]
    public async Task<ActionResult<ApiResponse<ClassDto>>> UpdateClass(int id, UpdateClassRequest r, CancellationToken ct) =>
        Ok(await classes.UpdateAsync(id, r, ct), "Đã cập nhật lớp chuyên đề.");

    [HttpPut("classes/{id:int}/main-lecturer")]
    public async Task<ActionResult<ApiResponse<ClassDto>>> SetMainLecturer(int id, SetMainLecturerRequest r, CancellationToken ct) =>
        Ok(await classes.SetMainLecturerAsync(id, r.LecturerId, ct), "Đã phân công giảng viên phụ trách chính.");

    [HttpPost("classes/{id:int}/open")]
    public async Task<ActionResult<ApiResponse<ClassDto>>> OpenClass(int id, CancellationToken ct) =>
        Ok(await classes.OpenAsync(id, ct), "Đã mở lớp chuyên đề.");

    [HttpPost("classes/{id:int}/lock")]
    public async Task<ActionResult<ApiResponse<ChangeClassStatusResult>>> LockClass(int id, CancellationToken ct) =>
        Ok(await classes.LockAsync(id, ct), "Đã khóa lớp chuyên đề.");

    [HttpPost("classes/{id:int}/unlock")]
    public async Task<ActionResult<ApiResponse<ChangeClassStatusResult>>> UnlockClass(int id, CancellationToken ct) =>
        Ok(await classes.UnlockAsync(id, ct), "Đã mở khóa lớp chuyên đề.");

    [HttpPost("classes/{id:int}/close")]
    public async Task<ActionResult<ApiResponse<CloseClassResult>>> CloseClass(int id, CancellationToken ct) =>
        Ok(await classes.CloseAsync(id, ct), "Đã đóng lớp chuyên đề.");

    // ---------- Sinh viên trong lớp ----------
    [HttpGet("classes/{id:int}/students")]
    public async Task<ActionResult<ApiResponse<PagedResult<ClassStudentDto>>>> ListClassStudents(int id, [FromQuery] ClassStudentListQuery q, CancellationToken ct) =>
        Ok(await classes.ListStudentsAsync(id, q, ct));

    [HttpPost("classes/{id:int}/students")]
    public async Task<ActionResult<ApiResponse<AddStudentsResult>>> AddClassStudents(int id, AddClassStudentsRequest r, CancellationToken ct) =>
        Ok(await classes.AddStudentsAsync(id, r.StudentIds, ct), "Đã cập nhật danh sách sinh viên của lớp.");

    [HttpDelete("classes/{id:int}/students/{studentId:int}")]
    public async Task<ActionResult<ApiResponse>> RemoveClassStudent(int id, int studentId, CancellationToken ct)
    {
        await classes.RemoveStudentAsync(id, studentId, ct);
        return new OkObjectResult(ApiResponse.Ok("Đã gỡ sinh viên khỏi lớp."));
    }
}
