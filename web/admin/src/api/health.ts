import { apiGet } from './client'

export interface HealthDto {
  name: string
  version: string
  database: string
}

export function getHealth(signal?: AbortSignal): Promise<HealthDto> {
  return apiGet<HealthDto>('/api/health', signal)
}
