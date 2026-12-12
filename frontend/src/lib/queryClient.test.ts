import { MutationObserver } from '@tanstack/react-query'
import { toast } from 'sonner'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from './api'
import { createQueryClient } from './queryClient'

vi.mock('sonner', () => ({ toast: { error: vi.fn() } }))

const fail = () => Promise.reject(new ApiError('Bu kayıt hâlâ kullanımda.', 409))

async function run(onError?: (e: Error) => void) {
  const observer = new MutationObserver(createQueryClient(), { mutationFn: fail, onError })
  await observer.mutate().catch(() => {})
}

describe('createQueryClient', () => {
  beforeEach(() => vi.mocked(toast.error).mockClear())

  it('onError vermeyen değişiklik başarısız olunca hatayı gösterir', async () => {
    await run()
    expect(toast.error).toHaveBeenCalledWith('Bu kayıt hâlâ kullanımda.')
  })

  it('kendi onError’u olan değişiklikte ikinci bir bildirim göstermez', async () => {
    const own = vi.fn()
    await run(own)
    expect(own).toHaveBeenCalled()
    expect(toast.error).not.toHaveBeenCalled()
  })
})
