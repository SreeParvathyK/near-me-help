// <copyright file="home-page.component.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { Component, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import {
  DiscoveryApiService,
  ServiceCatalogCategory,
} from './core/api/discovery-api.service';
import { backendErrorMessage, backendFieldErrors } from './core/http/api-http-error';

@Component({
  selector: 'app-home-page',
  templateUrl: './home-page.component.html',
  styleUrl: './home-page.component.css',
  imports: [FormsModule, RouterLink],
})
export class HomePageComponent {
  private readonly router = inject(Router);
  private readonly discoveryApi = inject(DiscoveryApiService);

  categories: ServiceCatalogCategory[] = [];
  catalogLoading = true;
  catalogError = '';
  city = '';
  selectedCategoryId = '';

  browseServices(): void {
    void this.router.navigate(['/services'], {
      queryParams: {
        categoryId: this.selectedCategoryId || null,
        city: this.city.trim() || null,
      },
    });
  }

  loadCatalog(): void {
    this.catalogLoading = true;
    this.catalogError = '';
    this.discoveryApi.getServiceCatalog()
      .pipe(finalize(() => this.catalogLoading = false))
      .subscribe({
        next: (categories) => this.categories = categories,
        error: (error: unknown) => {
          const fields = backendFieldErrors(error);
          this.catalogError = backendErrorMessage(error)
            ?? Object.values(fields).flat()[0]
            ?? 'The service catalogue could not be loaded.';
        },
      });
  }

  constructor() {
    this.loadCatalog();
  }
}
