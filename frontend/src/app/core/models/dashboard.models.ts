export interface DashboardSummary {
  totalProjects: number;
  activeProjects: number;
  totalTasks: number;
  completedTasks: number;
  pendingTasks: number;
  overdueTasks: number;
}

export interface ProjectProgressItem {
  projectId: number;
  projectName: string;
  totalTasks: number;
  completedTasks: number;
  completionPercentage: number;
}

export interface TaskStatisticBucket {
  key: string;
  label: string;
  count: number;
}

export interface TaskStatistics {
  byStatus: TaskStatisticBucket[];
  byPriority: TaskStatisticBucket[];
}

export interface RecentActivityItem {
  id: number;
  projectId: number;
  projectName: string;
  userId: number;
  actorName: string;
  action: string;
  description: string;
  createdAt: string;
}
