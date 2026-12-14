export interface TaskComment {
  id: number;
  taskId: number;
  userId: number;
  authorName: string;
  message: string;
  createdAt: string;
}

export interface CreateCommentRequest {
  message: string;
}
