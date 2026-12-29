/** Top-level regex literals for Codacy (avoid per-call literals in handlers). */
export const DETAILS_ASSET_ID_RE = /Details\/(\d+)/;
export const EDIT_ROLE_ID_RE = /Edit\/(\d+)/;
export const REQUISITION_DETAILS_ID_RE = /Details\/(\d+)/;
export const AUTH_COOKIE_NAME_RE = /ASPXAUTH|\.ASPXAUTH/i;
export const LOGIN_OR_SESSION_EXPIRED_RE = /Login|session_expired/i;
export const LOGIN_OR_SESSION_INVALID_RE = /Login|session_invalid/i;
export const LOGIN_OR_SESSION_HIJACK_RE = /Login|session_hijack/i;
export const CHANGE_PASSWORD_URL_RE = /ChangePassword/i;
export const MFA_URL_RE = /VerifyMfa|SetupMfa/i;