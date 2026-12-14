import { TaskItemStatus, TaskPriority } from '../../core/models/task.models';
import { BadgeTone } from '../../shared/components/status-badge/status-badge.component';

export const TASK_STATUS_OPTIONS: readonly { value: TaskItemStatus; label: string }[] = [
  { value: 'ToDo', label: 'To Do' },
  { value: 'InProgress', label: 'In Progress' },
  { value: 'InReview', label: 'In Review' },
  { value: 'Completed', label: 'Completed' }
];

export const TASK_PRIORITY_OPTIONS: readonly { value: TaskPriority; label: string }[] = [
  { value: 'Low', label: 'Low' },
  { value: 'Medium', label: 'Medium' },
  { value: 'High', label: 'High' },
  { value: 'Critical', label: 'Critical' }
];

export function formatTaskStatus(status: TaskItemStatus): string {
  switch (status) {
    case 'ToDo':
      return 'To Do';
    case 'InProgress':
      return 'In Progress';
    case 'InReview':
      return 'In Review';
    default:
      return status;
  }
}

export function taskStatusTone(status: TaskItemStatus): BadgeTone {
  switch (status) {
    case 'Completed':
      return 'success';
    case 'InProgress':
      return 'primary';
    case 'InReview':
      return 'warning';
    default:
      return 'secondary';
  }
}

export function taskPriorityTone(priority: TaskPriority): BadgeTone {
  switch (priority) {
    case 'Critical':
      return 'danger';
    case 'High':
      return 'warning';
    case 'Medium':
      return 'primary';
    default:
      return 'secondary';
  }
}
