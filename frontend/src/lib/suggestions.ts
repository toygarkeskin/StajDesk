import { useQuery } from '@tanstack/react-query'
import { api } from './api'
import type { DirectoryEntry, Paged, StoreItem } from './types'

/** Formlardaki hazır seçenekler sistemde kayıtlı verilerden türetilir; ayrı bir liste tutulmaz. */
const useStaff = (departmentId?: number) => useQuery({
  queryKey: ['staff-suggest', departmentId ?? 'all'],
  queryFn: () => api.get<Paged<DirectoryEntry>>('/directory', { departmentId, pageSize: 200 }),
  staleTime: 5 * 60_000,
})

const useStores = () => useQuery({ queryKey: ['stores-lookup'], queryFn: () => api.get<Paged<StoreItem>>('/stores', { pageSize: 200 }), staleTime: 5 * 60_000 })

/** En çok geçen başta olacak şekilde, boş olmayan benzersiz değerler */
export function byFrequency(values: (string | null | undefined)[]) {
  const count = new Map<string, number>()
  for (const v of values) if (v?.trim()) count.set(v.trim(), (count.get(v.trim()) ?? 0) + 1)
  return [...count].sort((a, b) => b[1] - a[1] || a[0].localeCompare(b[0], 'tr')).map(([v]) => v)
}

/** Seçili departmanda hâlihazırda kullanılan unvan adları */
export function useDepartmentTitles(departmentId?: number) {
  const staff = useStaff(departmentId)
  return new Set(departmentId ? byFrequency((staff.data?.items ?? []).map((p) => p.jobTitle)) : [])
}

/** Lokasyon önerileri: mağazalar ve çalışan kayıtlarında kullanılan yerler. `preferred` seçili departmanınkidir. */
export function useLocations(departmentId?: number) {
  const all = useStaff()
  const dept = useStaff(departmentId)
  const stores = useStores()
  const store = stores.data?.items.find((s) => s.department?.id === departmentId)
  const preferred = departmentId ? store?.name ?? byFrequency((dept.data?.items ?? []).map((p) => p.location))[0] : undefined
  const options = [...new Set([
    ...byFrequency((all.data?.items ?? []).map((p) => p.location)),
    ...(stores.data?.items ?? []).map((s) => s.name),
  ])]
  return { options, preferred }
}
