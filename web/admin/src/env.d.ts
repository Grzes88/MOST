/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** API address for the built panel, e.g. `https://api.goodpages.eu`. Empty: same origin (Vite proxy). */
  readonly VITE_API_BASE_URL?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
