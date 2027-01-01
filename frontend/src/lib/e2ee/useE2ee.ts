import { useQuery } from '@tanstack/react-query'
import { useAuth } from '@/store/auth'
import { E2eeClient } from './client'

/** Uçtan uca şifreleme IndexedDB, WebAssembly ve güvenli bağlam (HTTPS ya da localhost) ister. */
export const e2eeSupported = () =>
  typeof window !== 'undefined' && window.isSecureContext && typeof indexedDB !== 'undefined' && typeof WebAssembly !== 'undefined' && !!crypto?.getRandomValues

/** Bu tarayıcı profilinin şifreleme istemcisi (tembel yüklenir; Olm WASM yalnızca mesajlaşma açılınca indirilir). */
export function useE2ee() {
  const userId = useAuth((s) => s.user?.id)
  // Demo oturumu cihaz anahtarı kaydedemez (salt okunur); istemci hiç başlatılmaz
  const isDemo = useAuth((s) => s.user?.isDemo)
  return useQuery({
    queryKey: ['e2ee-client', userId],
    queryFn: () => E2eeClient.create(userId!),
    enabled: !!userId && !isDemo && e2eeSupported(),
    staleTime: Infinity,
    gcTime: Infinity,
    retry: false,
  })
}
