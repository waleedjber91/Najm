import { useSyncExternalStore } from 'react';
import { api, getSession, setSession, subscribeSession } from '../api/client';
import type { AuthResponse } from '../api/types';

export function useSession() {
  return useSyncExternalStore(subscribeSession, getSession);
}

export async function requestCode(mobile: string) {
  await api.post('/auth/otp/request', { mobile, app: 'Admin' });
}

export async function verifyCode(mobile: string, code: string) {
  const auth = await api.post<AuthResponse>('/auth/otp/verify', { mobile, code, app: 'Admin' });
  setSession({ accessToken: auth.accessToken, refreshToken: auth.refreshToken, user: auth.user });
  return auth.user;
}

export async function signOut() {
  const current = getSession();
  setSession(null);
  if (current) {
    // Best effort: revoke the refresh token on the server.
    await api.post('/auth/logout', { refreshToken: current.refreshToken }).catch(() => undefined);
  }
}
