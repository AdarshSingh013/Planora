import { TaskItemStatus, TaskPriority } from './task.models';

export interface ProjectBoardCard {
  id: number;
  title: string;
  assignedTo: number | null;
  assigneeName: string | null;
  priority: TaskPriority;
  status: TaskItemStatus;
  dueDate: string | null;
  isOverdue: boolean;
  canChangeStatus: boolean;
}

export interface ProjectBoardColumn {
  status: TaskItemStatus;
  label: string;
  tasks: ProjectBoardCard[];
}

export interface ProjectBoard {
  projectId: number;
  projectName: string;
  canManage: boolean;
  columns: ProjectBoardColumn[];
}
