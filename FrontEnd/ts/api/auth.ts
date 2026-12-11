// Sign-in (api/Auth, user decision 2026-10-27). The browser's refresh token is an HttpOnly cookie these calls carry by
// themselves; the page never sees it. What comes back with a session (SignInDto) goes to session.ts, nowhere else.
import { get, post, put } from "./http.js";
import type {
  ChangePasswordRequest,
  ConfirmPasswordRequest,
  EnableTwoFactorRequest,
  FirstAdministratorRequest,
  PasswordLinkDto,
  PasswordLinkInfoDto,
  PersonSignInDto,
  RecoveryCodesDto,
  SignInDto,
  SignInEventDto,
  SignInRequest,
  TwoFactorSetupDto,
  TwoFactorStateDto,
} from "./types.js";

export function signIn(request: SignInRequest): Promise<SignInDto> {
  return post<SignInDto>("Auth/SignIn", request);
}

/** The two-step code (or a recovery code) with the ticket the password step gave. */
export function signInWithCode(ticket: string, code: string): Promise<SignInDto> {
  return post<SignInDto>("Auth/SignIn/Code", { ticket, code });
}

export function refresh(): Promise<SignInDto> {
  return post<SignInDto>("Auth/Refresh", {});
}

export function signOut(): Promise<void> {
  return post<void>("Auth/SignOut", {});
}

export function signOutEverywhere(): Promise<void> {
  return post<void>("Auth/SignOutEverywhere", {});
}

export function changePassword(request: ChangePasswordRequest): Promise<SignInDto> {
  return put<SignInDto>("Auth/Password", request);
}

export function getPasswordLink(token: string): Promise<PasswordLinkInfoDto> {
  return get<PasswordLinkInfoDto>(`Auth/Link?token=${encodeURIComponent(token)}`);
}

export function setPassword(token: string, password: string): Promise<PasswordLinkInfoDto> {
  return post<PasswordLinkInfoDto>("Auth/Link", { token, password });
}

/** A new installation's first administrator, with the server's setup code; they are signed in (setup.html). */
export function firstAdministrator(request: FirstAdministratorRequest): Promise<SignInDto> {
  return post<SignInDto>("Auth/FirstAdministrator", request);
}

export function getTwoFactor(): Promise<TwoFactorStateDto> {
  return get<TwoFactorStateDto>("Auth/TwoFactor");
}

export function setUpTwoFactor(): Promise<TwoFactorSetupDto> {
  return post<TwoFactorSetupDto>("Auth/TwoFactor/Setup", {});
}

export function enableTwoFactor(request: EnableTwoFactorRequest): Promise<RecoveryCodesDto> {
  return post<RecoveryCodesDto>("Auth/TwoFactor/Enable", request);
}

export function disableTwoFactor(request: ConfirmPasswordRequest): Promise<SignInDto> {
  return post<SignInDto>("Auth/TwoFactor/Disable", request);
}

export function newRecoveryCodes(request: ConfirmPasswordRequest): Promise<RecoveryCodesDto> {
  return post<RecoveryCodesDto>("Auth/TwoFactor/RecoveryCodes", request);
}

// ---- the administrator's side (api/SignIns)

export function getPersonSignIn(userId: string): Promise<PersonSignInDto> {
  return get<PersonSignInDto>(`SignIns/People/${userId}`);
}

/** A link that sets the person's password, to give them. */
export function makeSignInLink(userId: string): Promise<PasswordLinkDto> {
  return post<PasswordLinkDto>(`SignIns/People/${userId}/Link`, {});
}

export function unlockSignIn(userId: string): Promise<PersonSignInDto> {
  return post<PersonSignInDto>(`SignIns/People/${userId}/Unlock`, {});
}

export function getSignInEvents(take: number, person?: string | null): Promise<SignInEventDto[]> {
  return get<SignInEventDto[]>(`SignIns?take=${take}${person ? `&person=${encodeURIComponent(person)}` : ""}`);
}
