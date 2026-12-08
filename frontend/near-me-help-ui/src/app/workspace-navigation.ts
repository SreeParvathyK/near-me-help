// <copyright file="workspace-navigation.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
export type AppRole = 'customer' | 'provider' | 'admin';
export type BackendRole = 'Customer' | 'Provider' | 'Admin';
export type WorkspaceRole = AppRole | 'guest';

export type PageId =
  | 'customer-dashboard'
  | 'customer-services'
  | 'customer-bookings'
  | 'customer-reviews'
  | 'customer-profile'
  | 'provider-dashboard'
  | 'provider-services'
  | 'provider-requests'
  | 'provider-reviews'
  | 'provider-profile'
  | 'admin-dashboard'
  | 'admin-verification'
  | 'admin-users'
  | 'admin-bookings'
  | 'admin-complaints'
  | 'provider-details'
  | 'booking-form';

export interface WorkspacePage {
  id: PageId;
  path: string;
  label: string;
  title: string;
  description: string;
}

export interface NavigationItem {
  id: PageId;
  label: string;
  url: string;
}

export const APP_ROLES: AppRole[] = ['customer', 'provider', 'admin'];
export const BACKEND_ROLES: BackendRole[] = ['Customer', 'Provider', 'Admin'];

const APP_ROLE_TO_BACKEND_ROLE: Record<AppRole, BackendRole> = {
  customer: 'Customer',
  provider: 'Provider',
  admin: 'Admin',
};

export const ROLE_LABELS: Record<WorkspaceRole, string> = {
  customer: 'Customer',
  provider: 'Service Provider',
  admin: 'Administrator',
  guest: 'Guest browsing',
};

export const ROLE_PAGES: Record<AppRole, WorkspacePage[]> = {
  customer: [
    {
      id: 'customer-dashboard',
      path: 'dashboard',
      label: 'Dashboard',
      title: 'Welcome back',
      description: 'Find trusted local help and keep your bookings in one place.',
    },
    {
      id: 'customer-services',
      path: 'services',
      label: 'Discover Services',
      title: 'Find a local professional',
      description: 'Explore verified providers available for your home and everyday needs.',
    },
    {
      id: 'customer-bookings',
      path: 'bookings',
      label: 'My Bookings',
      title: 'My bookings',
      description: 'Review upcoming appointments and your recent service history.',
    },
    {
      id: 'customer-reviews',
      path: 'reviews',
      label: 'Reviews',
      title: 'Reviews',
      description: 'Share your experience and see what customers value in local providers.',
    },
    {
      id: 'customer-profile',
      path: 'profile',
      label: 'Profile',
      title: 'Your profile',
      description: 'View the identity information available for your account.',
    },
  ],
  provider: [
    {
      id: 'provider-dashboard',
      path: 'dashboard',
      label: 'Dashboard',
      title: 'Provider overview',
      description: 'A quick view of your service activity and requests.',
    },
    {
      id: 'provider-services',
      path: 'services',
      label: 'Manage Services',
      title: 'Manage your services',
      description: 'Keep your service offerings clear, current and easy to compare.',
    },
    {
      id: 'provider-requests',
      path: 'requests',
      label: 'Booking Requests',
      title: 'Booking requests',
      description: 'Review customer requests and update their status.',
    },
    /* Future enhancement: authenticated provider review summary.
    {
      id: 'provider-reviews',
      path: 'reviews',
      label: 'Reviews',
      title: 'Customer reviews',
      description: 'Understand how customers rate your work and service experience.',
    },
    */
    {
      id: 'provider-profile',
      path: 'profile',
      label: 'Profile',
      title: 'Provider profile',
      description: 'Manage the public details customers see before booking.',
    },
  ],
  admin: [
    {
      id: 'admin-dashboard',
      path: 'dashboard',
      label: 'Dashboard',
      title: 'Administration overview',
      description: 'Monitor platform activity and work that needs attention.',
    },
    {
      id: 'admin-verification',
      path: 'verification',
      label: 'Provider Verification',
      title: 'Provider verification',
      description: 'Review provider applications before they appear as verified.',
    },
    /* Future enhancement: admin user management.
    {
      id: 'admin-users',
      path: 'users',
      label: 'User Management',
      title: 'User management',
      description: 'User administration is not available yet.',
    },
    */
    /* Future enhancement: platform-wide booking administration.
    {
      id: 'admin-bookings',
      path: 'bookings',
      label: 'Bookings',
      title: 'Platform bookings',
      description: 'Platform-wide booking administration is unavailable.',
    },
    */
    /* Future enhancement: complaint administration.
    {
      id: 'admin-complaints',
      path: 'complaints',
      label: 'Complaints',
      title: 'Complaints',
      description: 'Complaint administration is unavailable.',
    },
    */
  ],
};

const ROLE_NAV_ITEMS: Record<AppRole, NavigationItem[]> = {
  customer: createRoleItems('customer'),
  provider: createRoleItems('provider'),
  admin: createRoleItems('admin'),
};

function createRoleItems(role: AppRole): NavigationItem[] {
  return ROLE_PAGES[role].map((page) => ({
    id: page.id,
    label: page.label,
    url: `/${role}/${page.path}`,
  }));
}

export function isAppRole(value: string): value is AppRole {
  return APP_ROLES.includes(value as AppRole);
}

export function isBackendRole(value: string): value is BackendRole {
  return BACKEND_ROLES.includes(value as BackendRole);
}

export function backendRoleFor(role: AppRole): BackendRole {
  return APP_ROLE_TO_BACKEND_ROLE[role];
}

export function appRoleFor(role: string): AppRole | null {
  switch (role) {
    case 'Customer':
      return 'customer';
    case 'Provider':
      return 'provider';
    case 'Admin':
      return 'admin';
    default:
      return null;
  }
}

export function createNavigation(role: AppRole, additions: NavigationItem[] = []): NavigationItem[] {
  return additions.length ? [...ROLE_NAV_ITEMS[role], ...additions] : ROLE_NAV_ITEMS[role];
}
