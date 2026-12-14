namespace TaskFlow.Api.Dtos.Dashboard;

public sealed record TaskStatisticBucketDto(
    string Key,
    string Label,
    int Count);

public sealed record TaskStatisticsDto(
    IReadOnlyList<TaskStatisticBucketDto> ByStatus,
    IReadOnlyList<TaskStatisticBucketDto> ByPriority);
