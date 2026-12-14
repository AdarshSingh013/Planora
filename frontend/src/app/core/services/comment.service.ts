import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { CreateCommentRequest, TaskComment } from '../models/comment.models';
import { ApiService } from './api.service';

@Injectable({
  providedIn: 'root'
})
export class CommentService {
  private readonly api = inject(ApiService);

  getComments(taskId: number): Observable<TaskComment[]> {
    return this.api.get<TaskComment[]>(`/tasks/${taskId}/comments`);
  }

  addComment(taskId: number, message: string): Observable<TaskComment> {
    return this.api.post<CreateCommentRequest, TaskComment>(`/tasks/${taskId}/comments`, {
      message
    });
  }
}
