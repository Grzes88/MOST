import { api } from './http'

export interface HealthDto {
  name: string
  version: string
  database: string
}

export function getHealth(): Promise<HealthDto> {
  return api.get<HealthDto>('/api/health')
}
