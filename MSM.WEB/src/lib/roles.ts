/** The server calls this role "Admin". It runs the platform and does not use projects; each project has its own Owner and Maintainers. */
export const isSuperAdmin = (role: string) => role === 'Admin';

export const roleLabel = (role: string) => (isSuperAdmin(role) ? 'Super Admin' : role);
