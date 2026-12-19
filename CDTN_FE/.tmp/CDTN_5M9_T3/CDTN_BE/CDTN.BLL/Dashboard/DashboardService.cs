using CDTN.BLL.Common;
using CDTN.DAL;
using CDTN.DAL.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDTN.BLL.Dashboard;

public interface IDashboardService
{
    Task<DashboardStatisticsDto> GetAsync(DashboardQuery query, CancellationToken ct = default);
}

public sealed class DashboardService(AppDbContext db, ICurrentUser user, IClassViewAccess classView) : IDashboardService
{
    public async Task<DashboardStatisticsDto> GetAsync(DashboardQuery query, CancellationToken ct = default)
    {
        if (user.Role is not (UserRole.Admin or UserRole.Lecturer))
            throw AppException.Forbidden(ErrorCodes.Forbidden, "Bạn không có quyền xem thống kê này.");

        var visible = await classView.VisibleClassesAsync(ct: ct);
        var classOptions = await visible.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Select(c => new DashboardClassOption(c.Id, c.Code, c.Name, c.Status)).ToListAsync(ct);

        if (query.ClassId is not null)
        {
            if (classOptions.All(c => c.Id != query.ClassId.Value))
                throw AppException.NotFound(ErrorCodes.NotFound, "Không tìm thấy lớp chuyên đề hoặc bạn không được cấp quyền truy cập.");
            visible = visible.Where(c => c.Id == query.ClassId.Value);
        }

        var selectedClasses = query.ClassId is null
            ? classOptions
            : classOptions.Where(c => c.Id == query.ClassId.Value).ToList();
        var classIds = selectedClasses.Select(c => c.Id).ToArray();
        var classCounts = new ClassStatusStatistics(
            selectedClasses.Count,
            selectedClasses.Count(c => c.Status == ClassStatus.Draft),
            selectedClasses.Count(c => c.Status == ClassStatus.Open),
            selectedClasses.Count(c => c.Status == ClassStatus.Locked),
            selectedClasses.Count(c => c.Status == ClassStatus.Closed));

        if (classIds.Length == 0)
            return new(query.ClassId, classOptions, classCounts, 0, 0, 0, new(0, 0, 0, 0, 0));

        int[] mainClassIds;
        int[] accessibleLecturerGroupIds;
        if (user.Role == UserRole.Admin)
        {
            mainClassIds = classIds;
            accessibleLecturerGroupIds = await db.LecturerGroups.AsNoTracking()
                .Where(g => classIds.Contains(g.ClassId)).Select(g => g.Id).Distinct().ToArrayAsync(ct);
        }
        else
        {
            mainClassIds = await db.TopicClasses.AsNoTracking()
                .Where(c => classIds.Contains(c.Id) && c.MainLecturerId == user.UserId)
                .Select(c => c.Id).ToArrayAsync(ct);
            accessibleLecturerGroupIds = await db.LecturerGroups.AsNoTracking()
                .Where(g => classIds.Contains(g.ClassId)
                    && (mainClassIds.Contains(g.ClassId)
                        || (g.IsActive && g.Members.Any(m => m.LecturerId == user.UserId))))
                .Select(g => g.Id).Distinct().ToArrayAsync(ct);
        }

        var topics = db.Topics.AsNoTracking().Where(t => accessibleLecturerGroupIds.Contains(t.LecturerGroupId));
        var requests = db.TopicRequests.AsNoTracking().Where(r => accessibleLecturerGroupIds.Contains(r.LecturerGroupId));
        var assignments = db.TopicAssignments.AsNoTracking()
            .Where(a => a.UnassignedAt == null && accessibleLecturerGroupIds.Contains(a.Topic.LecturerGroupId));

        var topicCount = await topics.CountAsync(ct);
        var pendingRequestCount = await requests.CountAsync(r => r.Status == RequestStatus.Pending, ct);
        var activeStudentGroupCount = user.Role == UserRole.Admin
            ? await db.StudentGroups.AsNoTracking().CountAsync(g => classIds.Contains(g.ClassId) && g.Status == StudentGroupStatus.Active, ct)
            : await db.StudentGroups.AsNoTracking().CountAsync(g => classIds.Contains(g.ClassId)
                && g.Status == StudentGroupStatus.Active
                && (mainClassIds.Contains(g.ClassId)
                    || g.Assignments.Any(a => a.UnassignedAt == null && accessibleLecturerGroupIds.Contains(a.Topic.LecturerGroupId))
                    || g.Requests.Any(r => r.Status == RequestStatus.Pending && accessibleLecturerGroupIds.Contains(r.LecturerGroupId))), ct);

        var progress = await assignments.GroupBy(a => a.ProgressStatus)
            .Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        int Count(ProgressStatus status) => progress.FirstOrDefault(x => x.Status == status)?.Count ?? 0;
        var assignmentCounts = new AssignmentProgressStatistics(
            progress.Sum(x => x.Count), Count(ProgressStatus.NotStarted), Count(ProgressStatus.InProgress),
            Count(ProgressStatus.Suspended), Count(ProgressStatus.Completed));

        return new(query.ClassId, classOptions, classCounts, topicCount, pendingRequestCount, activeStudentGroupCount, assignmentCounts);
    }
}
