// <copyright file="app.config.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { API_CONFIG } from './core/api/api-config';
import { authenticationInterceptor } from './core/http/authentication.interceptor';
import { httpErrorInterceptor } from './core/http/http-error.interceptor';
import { environment } from '../environments/environment';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes),
    provideHttpClient(withInterceptors([httpErrorInterceptor, authenticationInterceptor])),
    { provide: API_CONFIG, useValue: environment.api },
  ]
};
