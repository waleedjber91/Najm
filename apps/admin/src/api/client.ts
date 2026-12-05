import { apiBaseUrl } from '../config/brand';
import type { AuthResponse } from './types';

/** An API failure. `title` is already localized by the server (Accept-Language). */
export class ApiError extends Error {
  readonly status: number;
  readonly code: string | null;

  constructor(status: number, code: string | null, title: string) {
    super(title);
    this.status = status;
    this.code = code;
  }
}

// ---- session (tokens) ----

const storageKey = 'admin.session';

export type Session = Pick<AuthResponse, 'accessToken' | 'refreshToken' | 'user'>;

let session: Session | null = readSession();
const listeners = new Set<() => void>();

function readSession(): Session | null {
  try {
    const raw = localStorage.getItem(storageKey);
    return raw ? (JSON.parse(raw) as Session) : null;
  } catch {
    return null;
  }
}

export function getSession(): Session | null {
  return session;
}

export function setSession(value: Session | null) {
  session = value;
  if (value) {
    localStorage.setItem(storageKey, JSON.stringify(value));
  } else {
    localStorage.removeItem(storageKey);
  }
  listeners.forEach((listener) => listener());
}

export function subscribeSession(listener: () => void) {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}

// ---- requests ----

let language = 'ar';

export function setApiLanguage(value: string) {
  language = value;
}

let refreshing: Promise<boolean> | null = null;

/** Exchanges the refresh token once, even when several requests hit 401 together. */
function refreshSession(): Promise<boolean> {
  const current = session;
  if (!current) {
    return Promise.resolve(false);
  }

  refreshing ??= fetch(`${apiBaseUrl}/api/v1/auth/refresh`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ refreshToken: current.refreshToken }),
  })
    .then(async (response) => {
      if (!response.ok) {
        setSession(null);
        return false;
      }
      const auth = (await response.json()) as AuthResponse;
      setSession({ accessToken: auth.accessToken, refreshToken: auth.refreshToken, user: auth.user });
      return true;
    })
    .catch(() => false)
    .finally(() => {
      refreshing = null;
    });
  return refreshing;
}

async function send(method: string, path: string, body?: unknown, extraHeaders?: Record<string, string>): Promise<Response> {
  const headers: Record<string, string> = { 'Accept-Language': language, ...extraHeaders };
  const isForm = body instanceof FormData;
  if (body !== undefined && !isForm) {
    headers['Content-Type'] = 'application/json';
  }
  if (session) {
    headers.Authorization = `Bearer ${session.accessToken}`;
  }
  return fetch(`${apiBaseUrl}/api/v1${path}`, {
    method,
    headers,
    // The browser sets the multipart boundary for FormData itself.
    body: body === undefined ? undefined : isForm ? body : JSON.stringify(body),
  });
}

export async function request<T>(method: string, path: string, body?: unknown, headers?: Record<string, string>): Promise<T> {
  let response = await send(method, path, body, headers);
  if (response.status === 401 && session && (await refreshSession())) {
    response = await send(method, path, body, headers);
  }

  if (!response.ok) {
    let code: string | null = null;
    let title = response.statusText || `HTTP ${response.status}`;
    try {
      const problem = (await response.json()) as { code?: string; title?: string; errors?: Record<string, string[]> };
      code = problem.code ?? null;
      const firstValidation = problem.errors ? Object.values(problem.errors).flat()[0] : undefined;
      title = firstValidation ?? problem.title ?? title;
    } catch {
      // Not JSON.
    }
    if (response.status === 401) {
      setSession(null);
    }
    throw new ApiError(response.status, code, title);
  }

  if (response.status === 204) {
    return undefined as T;
  }
  const text = await response.text();
  return (text ? JSON.parse(text) : undefined) as T;
}

export const api = {
  get: <T>(path: string) => request<T>('GET', path),
  post: <T>(path: string, body?: unknown, headers?: Record<string, string>) => request<T>('POST', path, body ?? {}, headers),
  put: <T>(path: string, body: unknown) => request<T>('PUT', path, body),
  delete: <T = void>(path: string) => request<T>('DELETE', path),
  /** Sends one file as multipart/form-data under the field name `file`. */
  upload: <T>(path: string, file: File, method = 'PUT') => {
    const form = new FormData();
    form.append('file', file);
    return request<T>(method, path, form);
  },
};

/** Full URL of a path served by the API (such as a vehicle make logo). */
export function apiUrl(path: string): string {
  return `${apiBaseUrl}${path}`;
}

/** Builds a query string, skipping empty values; arrays repeat the key. */
export function query(params: Record<string, string | number | undefined | null | string[]>): string {
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (Array.isArray(value)) {
      value.forEach((v) => search.append(key, v));
    } else if (value !== undefined && value !== null && value !== '') {
      search.set(key, String(value));
    }
  }
  const text = search.toString();
  return text ? `?${text}` : '';
}

/** Downloads a file (e.g. a CSV export) with the signed-in session and saves it under the server's file name. */
export async function download(path: string, fallbackName: string): Promise<void> {
  let response = await send('GET', path);
  if (response.status === 401 && session && (await refreshSession())) {
    response = await send('GET', path);
  }
  if (!response.ok) {
    let code: string | null = null;
    let title = `HTTP ${response.status}`;
    try {
      const problem = (await response.json()) as { code?: string; title?: string };
      code = problem.code ?? null;
      title = problem.title ?? title;
    } catch {
      // Not JSON.
    }
    throw new ApiError(response.status, code, title);
  }
  const name = /filename="?([^";]+)"?/.exec(response.headers.get('Content-Disposition') ?? '')?.[1] ?? fallbackName;
  const url = URL.createObjectURL(await response.blob());
  const link = document.createElement('a');
  link.href = url;
  link.download = name;
  document.body.appendChild(link);
  link.click();
  link.remove();
  URL.revokeObjectURL(url);
}
