import axios from "axios"
import type { InternalAxiosRequestConfig } from "axios"
import { text } from "../i18n"
import type { RegistrationFailure } from "../types"

/**
 * Grows when the user signs out. Responses to requests of an earlier session are dropped,
 * so a late one cannot show the data of one user to the next.
 */
let sessionVersion = 0

const requestSessions = new WeakMap<InternalAxiosRequestConfig, number>()

export function invalidateApiSession(): void {
  sessionVersion++
}

/** Axios cancel from a previous session, including the RTK-serialized form after unwrap(). */
export function isApiSessionCanceled(error: unknown): boolean {
  if (axios.isCancel(error)) return true
  return (
    typeof error === "object" &&
    error !== null &&
    "code" in error &&
    error.code === "ERR_CANCELED"
  )
}

/**
 * Single Axios instance used by the API service layer.
 * Presentation components never talk to Axios directly - only thunks do,
 * and only through the services in this folder.
 */
export const apiClient = axios.create({
  baseURL: import.meta.env.VITE_API_BASE_URL ?? "/api",
  headers: { "Content-Type": "application/json" },
  // The access token is in a cookie of the API host.
  withCredentials: true,
})

// Synchronous, so that a request remembers the session in which it was sent.
apiClient.interceptors.request.use((config) => {
  requestSessions.set(config, sessionVersion)
  return config
}, undefined, { synchronous: true })

apiClient.interceptors.response.use(
  (response) => {
    if (requestSessions.get(response.config) !== sessionVersion) {
      throw new axios.CanceledError("Session changed")
    }

    return response
  },
  (error) => {
    if (
      axios.isAxiosError(error) &&
      error.config &&
      requestSessions.get(error.config) !== sessionVersion
    ) {
      throw new axios.CanceledError("Session changed")
    }

    return Promise.reject(error)
  }
)

export function isUnauthorized(error: unknown): boolean {
  return axios.isAxiosError(error) && error.response?.status === 401
}

/*
 * The API sends a code with each error that has its own text here.
 * Its English message is never shown: an error without a known code gets the fallback.
 */

const registrationErrors: Record<string, string> = {
  IpBlocked: "auth.registrationBlocked",
  EmailAlreadyRegistered: "auth.emailAlreadyRegistered",
  TooManyAttempts: "auth.tooManyCodes",
  CodeExpired: "auth.codeExpired",
  CodeRequired: "auth.requestNewCode",
  EmailSendFailed: "errors.sendCode",
  EmailQuotaReached: "auth.emailQuotaReached",
  TryAgain: "errors.generic",
}

const learningErrors: Record<string, string> = {
  DuplicateFront: "errors.duplicateFront",
  AccountLimitReached: "errors.accountLimit",
  SetNotFound: "sets.setNotFound",
  CardNotFound: "errors.cardNotFound",
  NoCards: "errors.noCards",
}

/** Keeps the error code and the number of attempts left, which the registration dialog needs. */
export function readRegistrationFailure(error: unknown, fallback: string): RegistrationFailure {
  if (axios.isAxiosError(error)) {
    const data = error.response?.data as { code?: unknown; attemptsRemaining?: unknown } | undefined

    if (typeof data?.code === "string") {
      return {
        code: data.code,
        message: registrationErrors[data.code] ?? fallback,
        attemptsRemaining: typeof data.attemptsRemaining === "number" ? data.attemptsRemaining : null,
      }
    }

    if (error.code === "ERR_NETWORK") {
      return {
        code: "Network",
        message: "errors.network",
        attemptsRemaining: null,
      }
    }
  }

  return { code: "Unknown", message: fallback, attemptsRemaining: null }
}

/**
 * Turns any failure into a friendly message.
 * Raw JavaScript errors and server messages are never surfaced to the user.
 */
export function toErrorMessage(error: unknown, fallback = "errors.generic"): string {
  if (axios.isAxiosError(error)) {
    const data = error.response?.data as
      | { code?: unknown; front?: unknown; limit?: unknown; used?: unknown }
      | undefined
    if (typeof data?.code === "string" && learningErrors[data.code]) {
      return text(learningErrors[data.code], { front: data.front, limit: data.limit, used: data.used })
    }

    if (error.code === "ERR_NETWORK") return "errors.network"
  }
  return fallback
}

/** Google sign-in errors are translated by their code from the API. */
export function googleAuthError(error: unknown, fallback: string): string {
  if (axios.isAxiosError(error)) {
    const data = error.response?.data as { code?: unknown } | undefined
    const messages: Record<string, string> = {
      InvalidGoogleToken: "auth.googleInvalidToken",
      EmailAlreadyRegistered: "auth.googleEmailAlreadyRegistered",
      TryAgain: "auth.googleTryAgain",
      CouldNotCreateAccount: "auth.googleCreateFailed",
    }
    if (typeof data?.code === "string" && messages[data.code]) return messages[data.code]
    if (error.code === "ERR_NETWORK") return "errors.network"
  }
  return fallback
}
