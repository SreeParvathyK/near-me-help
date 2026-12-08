// <copyright file="default-layout.component.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { Component, DestroyRef, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import {
  ContainerComponent,
  SidebarBrandComponent,
  SidebarComponent,
  SidebarFooterComponent,
  SidebarHeaderComponent,
  SidebarToggleDirective,
  SidebarTogglerDirective,
} from '@coreui/angular';
import { DefaultFooterComponent } from './default-footer.component';
import { DefaultHeaderComponent } from './default-header.component';
import { AppRole, createNavigation, isAppRole } from './workspace-navigation';

@Component({
  selector: 'app-default-layout',
  templateUrl: './default-layout.component.html',
  styleUrl: './default-layout.component.css',
  imports: [
    ContainerComponent,
    DefaultFooterComponent,
    DefaultHeaderComponent,
    RouterLink,
    RouterLinkActive,
    RouterOutlet,
    SidebarBrandComponent,
    SidebarComponent,
    SidebarFooterComponent,
    SidebarHeaderComponent,
    SidebarToggleDirective,
    SidebarTogglerDirective,
  ],
})
export class DefaultLayoutComponent {
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  activeRole: AppRole = 'customer';
  navItems = createNavigation(this.activeRole);

  constructor() {
    this.updateRoleFromUrl();
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(() => this.updateRoleFromUrl());
  }

  private updateRoleFromUrl(): void {
    const role = this.router.url.split('/')[1] ?? '';
    if (isAppRole(role) && role !== this.activeRole) {
      this.activeRole = role;
      this.navItems = createNavigation(role);
    }
  }
}
