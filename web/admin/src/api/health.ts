export interface HealthDto {
  name: string
  version: string
  database: string
}

export async function getHealth(signal?: AbortSignal): Promise<HealthDto> {
  const response = await fetch('/api/health', signal ? { signal } : {})

  if (!response.ok) {
    throw new Error(`GET /api/health returned ${response.status}`)
  }

  return (await response.json()) as HealthDto
}
