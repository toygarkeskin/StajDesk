import { MutationCache, QueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'
import { ApiError, errorMessage } from './api'

/**
 * Uygulamanın sorgu istemcisi. Kendi `onError`'u olmayan bir değişiklik (ör. silme) başarısız olursa kullanıcıya yine de
 * hata gösterilir: aksi hâlde düğmeye basılır, hiçbir şey olmaz ve nedeni anlaşılmaz.
 */
export function createQueryClient() {
  return new QueryClient({
    mutationCache: new MutationCache({
      onError: (error, _variables, _context, mutation) => {
        if (!mutation.options.onError) toast.error(errorMessage(error))
      },
    }),
    defaultOptions: {
      queries: {
        staleTime: 15_000,
        refetchOnWindowFocus: false,
        retry: (count, err) => !(err instanceof ApiError && [400, 401, 403, 404].includes(err.status)) && count < 2,
      },
    },
  })
}
