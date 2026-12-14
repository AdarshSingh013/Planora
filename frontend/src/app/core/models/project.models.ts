import { UserRole } from './auth.models';

export type ProjectStatus = 'Planning' | 'Active' | 'Completed' | 'OnHold';

export interface ProjectSummary {
  id: number;
  projectName: string;
  description: string;
  startDate: string;
  endDate: string;
  status: ProjectStatus;
  managerId: number;
  managerName: string;
  createdBy: number;
  createdAt: string;
  memberCount: number;
}

export interface ProjectMember {
  userId: number;
  fullName: string;
  email: string;
  role: UserRole;
  isManager: boolean;
  joinedAt: string;
}

export interface ProjectDetail {
  id: number;
  projectName: string;
  description: string;
  startDate: string;
  endDate: string;
  status: ProjectStatus;
  managerId: number;
  managerName: string;
  createdBy: number;
  createdAt: string;
  canManage: boolean;
  members: ProjectMember[];
}

export interface CreateProjectRequest {
  projectName: string;
  description: string;
  startDate: string;
  endDate: string;
  status: ProjectStatus;
  managerId?: number;
}

export interface UpdateProjectRequest {
  projectName: string;
  description: string;
  startDate: string;
  endDate: string;
  status: ProjectStatus;
  managerId?: number;
}

export interface AddProjectMemberRequest {
  userId: number;
}
