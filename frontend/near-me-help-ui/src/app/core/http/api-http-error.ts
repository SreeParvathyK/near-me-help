// <copyright file="api-http-error.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { HttpErrorResponse } from '@angular/common/http';

export type BackendFieldErrors = Record<string, string[]>;

export interface BackendProblemDetails {
  readonly type?: string;
  readonly title?: string;
  readonly status?: number;
  readonly detail?: string;
  readonly instance?: string;
  readonly [key: string]: unknown;
}

export class ApiHttpError extends Error {
  readonly status: number;
  readonly statusText: string;
  readonly url: string | null;
  readonly backendError: unknown;
  readonly originalError: HttpErrorResponse;

  constructor(error: HttpErrorResponse) {
    super(`API request failed with status ${error.status}: ${error.statusText || 'Unknown error'}`);
    this.name = 'ApiHttpError';
    this.status = error.status;
    this.statusText = error.statusText;
    this.url = error.url;
    this.backendError = error.error;
    this.originalError = error;
  }
}

export function isApiHttpError(error: unknown): error is ApiHttpError {
  return error instanceof ApiHttpError;
}

export function backendFieldErrors(error: unknown): BackendFieldErrors {
  if (!isApiHttpError(error) || !error.backendError || typeof error.backendError !== 'object') {
    return {};
  }

  const body = error.backendError as Record<string, unknown>;
  return Object.fromEntries(
    Object.entries(body).filter(
      (entry): entry is [string, string[]] =>
        Array.isArray(entry[1]) && entry[1].every((message) => typeof message === 'string'),
    ),
  );
}

export function backendErrorMessage(error: unknown): string | null {
  if (!isApiHttpError(error) || !error.backendError || typeof error.backendError !== 'object') {
    return null;
  }

  const body = error.backendError as Partial<BackendProblemDetails>;
  return typeof body.title === 'string'
    ? body.title
    : typeof body.detail === 'string'
      ? body.detail
      : null;
}
