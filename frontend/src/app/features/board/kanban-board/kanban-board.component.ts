import { CdkDrag, CdkDragDrop, CdkDropList, CdkDropListGroup, moveItemInArray, transferArrayItem } from '@angular/cdk/drag-drop';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ProjectBoardCard, ProjectBoardColumn } from '../../../core/models/board.models';
import { ProjectMember, ProjectSummary } from '../../../core/models/project.models';
import { AuthService } from '../../../core/services/auth.service';
import { ProjectService } from '../../../core/services/project.service';
import { TaskService } from '../../../core/services/task.service';
import { StatusBadgeComponent } from '../../../shared/components/status-badge/status-badge.component';
import { TfIconComponent } from '../../../shared/components/tf-icon/tf-icon.component';
import { SpotlightTiltDirective } from '../../../shared/directives/spotlight-tilt.directive';
import { taskPriorityTone } from '../../tasks/task-labels';

@Component({
  selector: 'app-kanban-board',
  standalone: true,
  imports: [
    FormsModule,
    RouterLink,
    CdkDropListGroup,
    CdkDropList,
    CdkDrag,
    StatusBadgeComponent,
    TfIconComponent,
    SpotlightTiltDirective
  ],
  templateUrl: './kanban-board.component.html',
  styleUrl: './kanban-board.component.scss'
})
export class KanbanBoardComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly projectService = inject(ProjectService);
  private readonly taskService = inject(TaskService);
  private readonly authService = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly priorityTone = taskPriorityTone;
  protected readonly canCreateTask = computed(() => {
    const role = this.authService.currentUser()?.role;
    return role === 'Admin' || role === 'ProjectManager';
  });

  protected readonly accessibleProjects = signal<ProjectSummary[]>([]);
  protected readonly selectedProjectId = signal<number>(0);
  protected readonly projectName = signal<string>('');
  protected readonly canManageProject = signal<boolean>(false);
  protected readonly members = signal<ProjectMember[]>([]);
  protected readonly columns = signal<ProjectBoardColumn[]>([]);

  protected readonly assigneeFilter = signal<string>('ALL');
  protected readonly loadingProjects = signal(true);
  protected readonly loadingBoard = signal(false);
  protected readonly savingTaskId = signal<number | null>(null);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly visibleColumns = computed(() => {
    const filter = this.assigneeFilter();
    return this.columns().map((column) => {
      const filteredTasks = column.tasks.filter((card) => {
        if (filter === 'ALL') return true;
        if (filter === 'UNASSIGNED') return card.assignedTo === null;
        return card.assignedTo === Number(filter);
      });
      return {
        ...column,
        tasks: filteredTasks
      };
    });
  });

  ngOnInit(): void {
    const routeProjectId = Number(this.route.snapshot.paramMap.get('id') ?? 0);
    this.loadAccessibleProjects(routeProjectId);
  }

  protected onProjectSelected(projectIdValue: number | string): void {
    const projectId = Number(projectIdValue);
    if (!projectId || Number.isNaN(projectId)) {
      return;
    }

    this.assigneeFilter.set('ALL');
    void this.router.navigate(['/projects', projectId, 'board']);
    this.loadBoardForProject(projectId);
  }

  protected onAssigneeFilterChange(value: string): void {
    this.assigneeFilter.set(value);
  }

  protected refreshBoard(): void {
    const projectId = this.selectedProjectId();
    if (projectId > 0) {
      this.loadBoardForProject(projectId);
    }
  }

  protected onCardDrop(event: CdkDragDrop<ProjectBoardCard[]>, targetColumn: ProjectBoardColumn): void {
    const card = event.item.data as ProjectBoardCard;
    if (!card || !card.canChangeStatus || this.savingTaskId() !== null) {
      return;
    }

    const sourceStatus = event.previousContainer.id;
    const targetStatus = targetColumn.status;

    if (sourceStatus === targetStatus) {
      const currentCols = this.cloneColumns(this.columns());
      const col = currentCols.find((c) => c.status === targetStatus);
      if (col) {
        moveItemInArray(col.tasks, event.previousIndex, event.currentIndex);
        this.columns.set(currentCols);
      }
      return;
    }

    // Snapshot before optimistic update for clean rollback on API failure
    const rollbackSnapshot = this.cloneColumns(this.columns());
    const updatedCols = this.cloneColumns(this.columns());

    const sourceCol = updatedCols.find((c) => c.status === sourceStatus);
    const destCol = updatedCols.find((c) => c.status === targetStatus);
    if (!sourceCol || !destCol) {
      return;
    }

    const sourceIdx = sourceCol.tasks.findIndex((t) => t.id === card.id);
    if (sourceIdx === -1) {
      return;
    }

    const destinationInsertIdx = Math.min(event.currentIndex, destCol.tasks.length);
    transferArrayItem(sourceCol.tasks, destCol.tasks, sourceIdx, destinationInsertIdx);
    destCol.tasks[destinationInsertIdx] = {
      ...destCol.tasks[destinationInsertIdx],
      status: targetStatus
    };

    this.errorMessage.set(null);
    this.savingTaskId.set(card.id);
    this.columns.set(updatedCols);

    this.taskService
      .updateTaskStatus(card.id, targetStatus)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (updatedTask) => {
          this.savingTaskId.set(null);
          this.columns.update((cols) =>
            cols.map((col) => ({
              ...col,
              tasks: col.tasks.map((item) =>
                item.id === updatedTask.id
                  ? {
                      ...item,
                      status: updatedTask.status,
                      isOverdue: updatedTask.isOverdue,
                      assigneeName: updatedTask.assigneeName,
                      assignedTo: updatedTask.assignedTo
                    }
                  : item
              )
            }))
          );
        },
        error: (err: Error) => {
          this.savingTaskId.set(null);
          this.columns.set(rollbackSnapshot);
          this.errorMessage.set(`Could not move "${card.title}": ${err.message}`);
        }
      });
  }

  private loadAccessibleProjects(preferredProjectId: number): void {
    this.loadingProjects.set(true);
    this.errorMessage.set(null);

    this.projectService
      .getProjects('', '', 1, 100)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          this.accessibleProjects.set(result.items);
          this.loadingProjects.set(false);

          const initialId =
            preferredProjectId > 0
              ? preferredProjectId
              : result.items[0]?.id ?? 0;

          if (initialId > 0) {
            this.loadBoardForProject(initialId);
          }
        },
        error: (err: Error) => {
          this.loadingProjects.set(false);
          this.errorMessage.set(err.message);
        }
      });
  }

  private loadBoardForProject(projectId: number): void {
    this.selectedProjectId.set(projectId);
    this.loadingBoard.set(true);
    this.errorMessage.set(null);

    this.projectService
      .getProjectBoard(projectId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (board) => {
          this.projectName.set(board.projectName);
          this.canManageProject.set(board.canManage);
          this.columns.set(this.cloneColumns(board.columns));
          this.loadingBoard.set(false);
          this.loadProjectMembers(projectId);
        },
        error: (err: Error) => {
          this.loadingBoard.set(false);
          this.columns.set([]);
          this.errorMessage.set(err.message);
        }
      });
  }

  private loadProjectMembers(projectId: number): void {
    this.projectService
      .getMembers(projectId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (members) => this.members.set(members),
        error: () => this.members.set([])
      });
  }

  private cloneColumns(source: ProjectBoardColumn[]): ProjectBoardColumn[] {
    return source.map((col) => ({
      ...col,
      tasks: col.tasks.map((card) => ({ ...card }))
    }));
  }
}
