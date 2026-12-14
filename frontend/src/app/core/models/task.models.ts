export type TaskPriority = 'Low' | 'Medium' | 'High' | 'Critical';

export type TaskItemStatus = 'ToDo' | 'InProgress' | 'InReview' | 'Completed';

export interface TaskSummary {
  id: number;
  title: string;
  description: string;
  projectId: number;
  projectName: string;
  assignedTo: number | null;
  assigneeName: string | null;
  createdBy: number;
  createdByName: string;
  priority: TaskPriority;
  status: TaskItemStatus;
  dueDate: string | null;
  isOverdue: boolean;
  createdAt: string;
  updatedAt: string;
}

export interface TaskDetail extends TaskSummary {
  canManage: boolean;
  canChangeStatus: boolean;
}

export interface TaskFilterParams {
  search?: string;
  projectId?: number | null;
  status?: TaskItemStatus | '';
  priority?: TaskPriority | '';
  assignedTo?: number | null;
  dueFrom?: string;
  dueTo?: string;
  page?: number;
  pageSize?: number;
}

export interface CreateTaskRequest {
  title: string;
  description: string;
  projectId: number;
  assignedTo: number | null;
  priority: TaskPriority;
  dueDate: string | null;
}

export interface UpdateTaskRequest {
  title: string;
  description: string;
  assignedTo: number | null;
  priority: TaskPriority;
  status?: TaskItemStatus;
  dueDate: string | null;
}

export interface UpdateTaskStatusRequest {
  status: TaskItemStatus;
}
