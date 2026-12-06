import type { ApiClient } from '~/utils/api/client'

/** The panel's API client (plugins/api.client.ts). Pages and stores call the API only through it. */
export function useApi(): ApiClient {
  return useNuxtApp().$api
}
