export type NotificationType =
  | 'TaskAssigned'
  | 'TaskStatusChanged'
  | 'CommentAdded'
  | 'DeadlineReminder';

export interface NotificationItem {
  id: number;
  userId: number;
  taskId: number | null;
  taskTitle: string | null;
  projectId: number | null;
  projectName: string | null;
  message: string;
  type: NotificationType | string;
  isRead: boolean;
  reminderForDate: string | null;
  createdAt: string;
}

export interface NotificationsFeedResponse {
  items: NotificationItem[];
  page: number;
  pageSize: number;
  totalCount: number;
  unreadCount: number;
}
