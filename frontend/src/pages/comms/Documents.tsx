import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Download, FileText, Lock, Plus, Trash2 } from 'lucide-react'
import { useMemo, useState } from 'react'
import { toast } from 'sonner'
import { Badge, EmptyState, Field, FileUploader, Modal, PageHeader, QueryState, SearchInput, Spinner } from '@/components/ui'
import { useConfirm } from '@/components/confirm'
import { api, errorMessage } from '@/lib/api'
import { fmt } from '@/lib/format'
import { useDepartments } from '@/lib/queries'
import { DepartmentOptions } from '@/components/DepartmentOptions'
import type { DocumentItem, FileDto } from '@/lib/types'
import { useCan } from '@/store/auth'

export default function Documents() {
  const { can } = useCan()
  const qc = useQueryClient()
  const confirm = useConfirm()
  const [search, setSearch] = useState('')
  const q = useQuery({ queryKey: ['documents', search], queryFn: () => api.get<DocumentItem[]>('/documents', { search: search || undefined }) })
  const groups = useMemo(() => Object.entries((q.data ?? []).reduce<Record<string, DocumentItem[]>>((acc, d) => ((acc[d.category] ??= []).push(d), acc), {})), [q.data])
  const [open, setOpen] = useState(false)
  const departments = useDepartments()
  const [v, setV] = useState({ title: '', description: '', category: 'Genel', departmentId: '' })
  const [file, setFile] = useState<FileDto[]>([])
  const add = useMutation({
    mutationFn: () => api.post('/documents', { ...v, fileId: file[0].id, departmentId: v.departmentId ? Number(v.departmentId) : null }),
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['documents'] }); setOpen(false); setFile([]); setV({ title: '', description: '', category: 'Genel', departmentId: '' }); toast.success('Doküman eklendi.') },
    onError: (e) => toast.error(errorMessage(e)),
  })
  const del = useMutation({ mutationFn: (id: number) => api.del(`/documents/${id}`), onSuccess: () => qc.invalidateQueries({ queryKey: ['documents'] }) })
  return (
    <div className="max-w-6xl">
      <PageHeader eyebrow="Dosya merkezi" title="Dokümanlar" description="Politika, yönetmelik ve şablonlar. Departmana özel dokümanlar yalnızca o birime görünür." actions={can('documents.manage') && <button className="btn-primary" onClick={() => setOpen(true)}><Plus className="h-4 w-4" /> Doküman ekle</button>} />
      <div className="card-flat mb-6 p-3"><SearchInput className="sm:w-[28rem]" value={search} onChange={setSearch} placeholder="Doküman ara…" /></div>
      <QueryState query={q} empty={(d) => d.length === 0 && <div className="card"><EmptyState title="Doküman bulunamadı" /></div>}>
        {() => (
          <div className="space-y-6">
            {groups.map(([cat, docs]) => (
              <section key={cat} data-reveal className="grid gap-3 lg:grid-cols-[200px_minmax(0,1fr)]">
                <div className="lg:pt-3">
                  <h2 className="font-display text-base font-semibold break-words">{cat}</h2>
                  <p className="text-xs muted">{docs.length} dosya</p>
                </div>
                <ul className="space-y-2">
                  {docs.map((d) => (
                    <li key={d.id} className="card card-hover flex flex-wrap items-center gap-4 p-4">
                      <span className="grid h-14 w-11 shrink-0 place-items-center rounded-[4px_14px_4px_4px] bg-primary/12 text-primary" aria-hidden><span className="flex flex-col items-center gap-0.5"><FileText className="h-4 w-4" /><span className="text-[9px] font-bold uppercase">{d.file.fileName.split('.').pop()?.slice(0, 4)}</span></span></span>
                      <div className="min-w-0 flex-[1_1_14rem]">
                        <div className="flex items-center gap-2"><span className="truncate font-semibold text-fg">{d.title}</span>{d.department && <Badge tone="violet"><Lock className="h-3 w-3" /> {d.department.name}</Badge>}</div>
                        <div className="truncate text-xs muted">{d.description} · {fmt.bytes(d.file.size)} · {d.downloads} indirme · {fmt.date(d.createdAt)}</div>
                      </div>
                      <button className="btn-secondary btn-sm" onClick={() => api.download(`/files/${d.file.id}`, d.file.fileName).then(() => qc.invalidateQueries({ queryKey: ['documents'] }))}><Download className="h-3.5 w-3.5" /> İndir</button>
                      {can('documents.manage') && <button className="btn-ghost btn-icon text-danger-fg" aria-label="Sil" onClick={async () => (await confirm({ title: 'Dokümanı kaldır', message: d.title, danger: true, confirmText: 'Kaldır' })) && del.mutate(d.id)}><Trash2 className="h-4 w-4" /></button>}
                    </li>
                  ))}
                </ul>
              </section>
            ))}
          </div>
        )}
      </QueryState>
      <Modal open={open} onClose={() => setOpen(false)} title="Doküman ekle" footer={<><button className="btn-secondary" onClick={() => setOpen(false)}>Vazgeç</button><button className="btn-primary" disabled={!v.title.trim() || !file.length || add.isPending} onClick={() => add.mutate()}>{add.isPending && <Spinner />} Ekle</button></>}>
        <div className="space-y-4">
          <Field label="Başlık" required><input className="input" value={v.title} onChange={(e) => setV({ ...v, title: e.target.value })} /></Field>
          <Field label="Açıklama"><input className="input" value={v.description} onChange={(e) => setV({ ...v, description: e.target.value })} /></Field>
          <div className="grid gap-4 sm:grid-cols-2">
            <Field label="Kategori"><input className="input" list="doc-cats" value={v.category} onChange={(e) => setV({ ...v, category: e.target.value })} /><datalist id="doc-cats">{groups.map(([c]) => <option key={c} value={c} />)}</datalist></Field>
            <Field label="Görünürlük"><select className="input" value={v.departmentId} onChange={(e) => setV({ ...v, departmentId: e.target.value })}><option value="">Tüm çalışanlar</option><DepartmentOptions departments={departments.data} includeStores={false} /></select></Field>
          </div>
          <Field label="Dosya" required><FileUploader value={file} onChange={setFile} /></Field>
        </div>
      </Modal>
    </div>
  )
}
