/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** Base URL of the REST API. Without it requests go to "/api" on the host of the page. */
  readonly VITE_API_BASE_URL?: string
  readonly VITE_GOOGLE_CLIENT_ID?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
