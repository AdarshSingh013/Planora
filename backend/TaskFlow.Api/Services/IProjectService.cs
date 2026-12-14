using TaskFlow.Api.Dtos.Common;
using TaskFlow.Api.Dtos.Projects;

namespace TaskFlow.Api.Services;

/// <summary>
/// Application service for project CRUD and project membership management.
/// </summary>
public interface IProjectService
{
    Task<PagedResultDto<ProjectSummaryDto>> GetProjectsAsync(
        string? search,
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ProjectDetailDto> GetProjectByIdAsync(int projectId, CancellationToken cancellationToken = default);

    Task<ProjectDetailDto> CreateProjectAsync(
        CreateProjectRequestDto request,
        CancellationToken cancellationToken = default);

    Task<ProjectDetailDto> UpdateProjectAsync(
        int projectId,
        UpdateProjectRequestDto request,
        CancellationToken cancellationToken = default);

    Task DeleteProjectAsync(int projectId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProjectMemberDto>> GetMembersAsync(
        int projectId,
        CancellationToken cancellationToken = default);

    Task<ProjectBoardDto> GetProjectBoardAsync(
        int projectId,
        int? assignedTo = null,
        CancellationToken cancellationToken = default);

    Task<ProjectMemberDto> AddMemberAsync(
        int projectId,
        AddProjectMemberRequestDto request,
        CancellationToken cancellationToken = default);

    Task RemoveMemberAsync(
        int projectId,
        int userId,
        CancellationToken cancellationToken = default);
}
