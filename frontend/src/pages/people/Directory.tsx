import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Building2, Camera, Mail, MapPin, MessageSquare, Phone, Trash2 } from 'lucide-react'
import { useRef, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { toast } from 'sonner'
import { useAuth } from '@/store/auth'
import { Avatar, DefinitionList, Drawer, EmptyState, PageHeader, Pagination, QueryState, SearchInput } from '@/components/ui'
import { api, errorMessage, http } from '@/lib/api'
import { fmt } from '@/lib/format'
import { useDepartments } from '@/lib/queries'
import { DepartmentOptions } from '@/components/DepartmentOptions'
import type { DirectoryEntry, Paged } from '@/lib/types'

/** Yalnızca users.photo_manage (İK) yetkisi olanlara gösterilir; sunucu da aynı yetkiyi zorunlu kılar. */
function PhotoActions({ person }: { person: DirectoryEntry }) {
  const qc = useQueryClient()
  const me = useAuth((s) => s.user)
  const setUser = useAuth((s) => s.setUser)
  const input = useRef<HTMLInputElement>(null)
  const done = (fileId: string | null, msg: string) => {
    qc.invalidateQueries({ queryKey: ['directory'] })
    qc.invalidateQueries({ queryKey: ['directory-one'] })
    if (me && me.id === person.id) setUser({ ...me, photoFileId: fileId })
    toast.success(msg)
  }
  const upload = useMutation({
    mutationFn: async (file: File) => {
      const fd = new FormData()
      fd.append('file', file)
      const r = await http.put<{ data: { photoFileId: string } }>(`/users/${person.id}/photo`, fd, { headers: { 'Content-Type': 'multipart/form-data' } })
      return r.data.data.photoFileId
    },
    onSuccess: (id) => done(id, 'Fotoğraf güncellendi.'),
    onError: (e) => toast.error(errorMessage(e)),
  })
  const remove = useMutation({
    mutationFn: () => api.del(`/users/${person.id}/photo`),
    onSuccess: () => done(null, 'Fotoğraf kaldırıldı.'),
    onError: (e) => toast.error(errorMessage(e)),
  })
  return (
    <div className="mt-3 flex gap-2">
      <input ref={input} type="file" accept="image/png,image/jpeg,image/webp" className="sr-only" aria-label="Fotoğraf dosyası" data-testid="photo-input"
        onChange={(e) => { const f = e.target.files?.[0]; e.target.value = ''; if (f) upload.mutate(f) }} />
      <button type="button" className="btn-secondary text-xs" disabled={upload.isPending} onClick={() => input.current?.click()}><Camera className="h-3.5 w-3.5" />{person.photoFileId ? 'Fotoğrafı değiştir' : 'Fotoğraf yükle'}</button>
      {person.photoFileId && <button type="button" className="btn-secondary text-xs" disabled={remove.isPending} onClick={() => remove.mutate()}><Trash2 className="h-3.5 w-3.5" />Kaldır</button>}
    </div>
  )
}

export default function Directory() {
  const [sp, setSp] = useSearchParams()
  const [search, setSearch] = useState('')
  const [dept, setDept] = useState('')
  const [page, setPage] = useState(1)
  const departments = useDepartments()
  const params = { search: search || undefined, departmentId: dept || undefined, page, pageSize: 24 }
  const q = useQuery({ queryKey: ['directory', params], queryFn: () => api.get<Paged<DirectoryEntry>>('/directory', params), placeholderData: keepPreviousData })
  const selectedId = sp.get('u')
  const selected = useQuery({ queryKey: ['directory-one', selectedId], queryFn: () => api.get<DirectoryEntry>(`/directory/${encodeURIComponent(selectedId!)}`), retry: false, enabled: !!selectedId && !q.data?.items.some((x) => x.id === selectedId) })
  const person = q.data?.items.find((x) => x.id === selectedId) ?? selected.data ?? null
  const canManagePhoto = useAuth((s) => s.user?.permissions.includes('users.photo_manage') ?? false)

  return (
    <div>
      <PageHeader eyebrow="İnsanlar" title="Çalışan Rehberi" description="İş iletişim bilgileri. Kişisel veriler (doğum yılı, adres vb.) gösterilmez." />
      <div className="card-flat mb-6 flex flex-col gap-2 p-3 sm:flex-row">
        <SearchInput className="sm:flex-1" value={search} onChange={(v) => { setSearch(v); setPage(1) }} placeholder="Ad, unvan, departman veya e-posta…" />
        <select className="input sm:w-72" value={dept} onChange={(e) => { setDept(e.target.value); setPage(1) }} aria-label="Departman"><option value="">Tüm departmanlar</option><DepartmentOptions departments={departments.data} /></select>
      </div>
      {selected.isError && !person && <p role="alert" className="card-flat mb-4 p-3 text-sm">Bağlantıdaki çalışan açılamadı: {errorMessage(selected.error)}</p>}
      <QueryState query={q} empty={(d) => d.items.length === 0 && <div className="card"><EmptyState title="Çalışan bulunamadı" /></div>}>
        {(d) => (
          <>
            <div className="stagger grid grid-cols-1 gap-4 min-[480px]:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 2xl:grid-cols-6">
              {d.items.map((p) => (
                <button key={p.id} onClick={() => setSp({ u: p.id })} data-reveal className="card card-hover group relative flex cursor-pointer flex-col items-center !rounded-[999px_999px_24px_24px] px-4 pt-5 pb-5 text-center">
                  <span className="rounded-full p-1 ring-2 ring-line transition group-hover:ring-primary"><Avatar name={p.fullName} size={72} userId={p.id} photoId={p.photoFileId} /></span>
                  <span className="mt-3 block w-full min-w-0">
                    <span className="block truncate font-display font-semibold text-fg">{p.fullName}</span>
                    <span className="block truncate text-xs muted">{p.jobTitle}</span>
                    <span className="mt-2 inline-block max-w-full truncate rounded-full bg-canvas-2 px-3 py-1 text-[11px] font-semibold muted">{p.department?.name}</span>
                  </span>
                </button>
              ))}
            </div>
            <div className="card mt-4"><Pagination page={d.page} totalPages={d.totalPages} total={d.totalCount} onPage={setPage} /></div>
          </>
        )}
      </QueryState>
      <Drawer open={!!person} onClose={() => setSp({})} title={person?.fullName ?? ''} subtitle={person?.jobTitle} width="max-w-md">
        {person && (
          <div>
            <div className="card-tint flex flex-col items-center px-4 py-6 text-center"><Avatar name={person.fullName} size={80} userId={person.id} photoId={person.photoFileId} /><div className="mt-3 text-lg font-bold text-fg">{person.fullName}</div><div className="text-sm muted">{person.jobTitle}</div>
              {canManagePhoto && <PhotoActions person={person} />}</div>
            <div className="my-4 grid grid-cols-3 gap-2">
              <a href={`mailto:${person.email}`} className="btn-secondary flex-col gap-1 py-6 text-xs"><Mail className="h-4 w-4" />E-posta</a>
              {person.phone ? <a href={`tel:${person.phone.replace(/\s/g, '')}`} className="btn-secondary flex-col gap-1 py-6 text-xs"><Phone className="h-4 w-4" />Ara</a> : <span className="btn-secondary pointer-events-none flex-col gap-1 py-6 text-xs opacity-50"><Phone className="h-4 w-4" />Ara</span>}
              <Link to={`/messages?u=${person.id}`} className="btn-primary flex-col gap-1 py-6 text-xs"><MessageSquare className="h-4 w-4" />Mesaj</Link>
            </div>
            <DefinitionList items={[
              { label: 'Departman', value: <span className="inline-flex items-center gap-1.5"><Building2 className="h-3.5 w-3.5" />{person.department?.name}</span> },
              { label: 'Yönetici', value: person.manager?.fullName ?? '—' }, { label: 'E-posta', value: person.email }, { label: 'Telefon', value: person.phone ?? '—' },
              { label: 'Lokasyon', value: <span className="inline-flex items-center gap-1.5"><MapPin className="h-3.5 w-3.5" />{person.location ?? '—'}</span> }, { label: 'İşe başlama', value: fmt.date(person.hireDate) },
            ]} />
          </div>
        )}
      </Drawer>
    </div>
  )
}
