import { useQuery } from '@tanstack/react-query'
import { api } from './api'

export interface PublicTheme { active: 'new-year' | null }

/** Yılbaşı görünümü yayında mı? Açık ekranlar değişikliği en geç birkaç dakikada görür; istek başarısızsa görünüm normal kalır. */
export function useNewYear() {
  const q = useQuery({
    queryKey: ['public-theme'], queryFn: () => api.get<PublicTheme>('/public/theme'),
    staleTime: 60_000, refetchInterval: 3 * 60_000, refetchOnWindowFocus: true, retry: false,
  })
  return q.data?.active === 'new-year'
}

/** Kutlanan yıl: yılın ikinci yarısında gelecek yıl, ilk yarısında içinde bulunulan yıl. */
export const newYearOf = (now = new Date()) => now.getFullYear() + (now.getMonth() >= 6 ? 1 : 0)
