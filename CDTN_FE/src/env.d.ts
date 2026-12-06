/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** Đường dẫn gốc của API, mặc định "/api" (đi qua Vite proxy khi dev). */
  readonly VITE_API_BASE_URL?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
