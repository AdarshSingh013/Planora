import { UserRole } from './auth.models';

export interface UserListItem {
  id: number;
  fullName: string;
  email: string;
  role?: UserRole;
  isActive?: boolean;
  createdAt?: string;
}

export interface UpdateUserRoleRequest {
  role: UserRole;
}

export interface UpdateUserStatusRequest {
  isActive: boolean;
}
