import { describe, expect, it, vi } from 'vitest'
import { createApiClient } from '~/utils/api/client'
import type { SessionManager } from '~/utils/api/session'

function fakeSession(response: unknown) {
  return {
    request: vi.fn().mockResolvedValue(response),
    adopt: vi.fn(),
  }
}

describe('createApiClient', () => {
  it('changes the password and keeps this session with the returned token', async () => {
    const token = { accessToken: 'new', expiresAt: '2026-12-06T12:00:00Z' }
    const session = fakeSession(token)
    const api = createApiClient(session as unknown as SessionManager)

    await api.account.changePassword({ currentPassword: 'a', newPassword: 'b' })

    expect(session.request).toHaveBeenCalledWith('/api/account/password', {
      method: 'POST',
      body: JSON.stringify({ currentPassword: 'a', newPassword: 'b' }),
    })
    expect(session.adopt).toHaveBeenCalledWith(token)
  })

  it('searches operator workspaces with a trimmed term and paging', async () => {
    const session = fakeSession({ items: [] })
    const api = createApiClient(session as unknown as SessionManager)

    await api.operator.workspaces('  kuchnia ', 2, 12)

    expect(session.request).toHaveBeenCalledWith(
      '/api/operator/workspaces?page=2&pageSize=12&search=kuchnia',
    )
  })
})
