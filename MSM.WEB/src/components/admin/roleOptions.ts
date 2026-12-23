import { roleLabel } from '../../lib/roles';

export const ROLE_OPTIONS = [
  { value: 'Developer', label: roleLabel('Developer'), description: 'Works in projects' },
  { value: 'Admin', label: roleLabel('Admin'), description: 'Manages the platform only' },
];
