import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { BookOpen, CircleHelp, Eye, Plus, ThumbsUp } from 'lucide-react'
import { useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { toast } from 'sonner'
import { Badge, ColorDot, Drawer, EmptyState, Field, PageHeader, Pagination, QueryState, SearchInput, Spinner, Tabs, Toggle } from '@/components/ui'
import { api, errorMessage } from '@/lib/api'
import { fmt } from '@/lib/format'
import { useCategories } from '@/lib/queries'
import type { Article, ArticleListItem, Paged } from '@/lib/types'
import { useCan } from '@/store/auth'
import { cn } from '@/lib/utils'

export function ArticleEditor({ article, open, onClose }: { article?: Article | null; open: boolean; onClose: () => void }) {
  const qc = useQueryClient()
  const categories = useCategories()
  const [v, setV] = useState(() => ({ title: article?.title ?? '', summary: article?.summary ?? '', content: article?.content ?? '', categoryId: article?.categoryId ?? null as number | null, isFaq: article?.isFaq ?? false, isPublished: article?.isPublished ?? true }))
  const save = useMutation({
    mutationFn: () => (article ? api.put(`/kb/${article.id}`, v) : api.post('/kb', v)),
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['kb'] }); qc.invalidateQueries({ queryKey: ['article'] }); toast.success('Makale kaydedildi.'); onClose() },
    onError: (e) => toast.error(errorMessage(e)),
  })
  return (
    <Drawer open={open} onClose={onClose} title={article ? 'Makaleyi düzenle' : 'Yeni makale'} width="max-w-3xl"
      footer={<><button className="btn-secondary" onClick={onClose}>Vazgeç</button><button className="btn-primary" disabled={save.isPending} onClick={() => save.mutate()}>{save.isPending && <Spinner />} Kaydet</button></>}>
      <div className="space-y-4">
        <Field label="Başlık" required><input className="input" value={v.title} onChange={(e) => setV({ ...v, title: e.target.value })} /></Field>
        <Field label="Özet" required><input className="input" value={v.summary} onChange={(e) => setV({ ...v, summary: e.target.value })} /></Field>
        <div className="grid gap-4 sm:grid-cols-3">
          <Field label="Kategori"><select className="input" value={v.categoryId ?? ''} onChange={(e) => setV({ ...v, categoryId: e.target.value ? Number(e.target.value) : null })}><option value="">Seçilmedi</option>{categories.data?.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}</select></Field>
          <div className="pt-7"><Toggle checked={v.isFaq} onChange={(x) => setV({ ...v, isFaq: x })} label="SSS olarak göster" /></div>
          <div className="pt-7"><Toggle checked={v.isPublished} onChange={(x) => setV({ ...v, isPublished: x })} label="Yayında" /></div>
        </div>
        <Field label="İçerik (Markdown)" required help="## başlık, **kalın**, - liste, `kod` biçimleri desteklenir."><textarea className="input font-mono text-[13px]" rows={16} value={v.content} onChange={(e) => setV({ ...v, content: e.target.value })} /></Field>
      </div>
    </Drawer>
  )
}

export default function Knowledge() {
  const [sp, setSp] = useSearchParams()
  const faq = sp.get('faq') === '1'
  const { can } = useCan()
  const [search, setSearch] = useState('')
  const [categoryId, setCategoryId] = useState('')
  const [page, setPage] = useState(1)
  const [editor, setEditor] = useState(false)
  const categories = useCategories()
  const params = { search: search || undefined, categoryId: categoryId || undefined, faq: faq || undefined, page, pageSize: 12 }
  const q = useQuery({ queryKey: ['kb', params], queryFn: () => api.get<Paged<ArticleListItem>>('/kb', params), placeholderData: keepPreviousData })

  return (
    <div>
      <PageHeader eyebrow="Kütüphane" title="Bilgi Bankası & SSS" description="Sık karşılaşılan sorunların çözümleri ve kurum içi rehberler. Talep açmadan önce göz atın."
        actions={can('kb.manage') && <button className="btn-primary" onClick={() => setEditor(true)}><Plus className="h-4 w-4" /> Makale yaz</button>} />
      <div className="card-ink mb-6 px-5 py-8 sm:px-10 sm:py-10">
        <div className="relative z-10 mx-auto max-w-2xl">
          <h2 className="mb-4 text-center font-display text-2xl font-bold text-white sm:text-3xl">Nasıl yardımcı olabiliriz?</h2>
          <SearchInput className="[&_input]:h-14 [&_input]:!rounded-full [&_input]:text-base" value={search} onChange={(v) => { setSearch(v); setPage(1) }} placeholder="Ne arıyorsunuz? (VPN, şifre, yazıcı…)" />
          <select className="sr-only" value={categoryId} onChange={(e) => { setCategoryId(e.target.value); setPage(1) }} aria-label="Kategori"><option value="">Tüm kategoriler</option>{categories.data?.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}</select>
          <div className="mt-4 flex flex-wrap justify-center gap-2" aria-hidden>
            {[{ id: '', name: 'Tümü' }, ...(categories.data ?? [])].map((c) => (
              <button key={c.id} type="button" tabIndex={-1} onClick={() => { setCategoryId(String(c.id)); setPage(1) }}
                className={cn('cursor-pointer rounded-full px-3 py-1.5 text-xs font-semibold transition-colors', categoryId === String(c.id) ? 'bg-amber text-[#17243b]' : 'bg-white/10 text-white/80 hover:bg-white/20')}>{c.name}</button>
            ))}
          </div>
        </div>
      </div>
      <Tabs className="mb-5" value={faq ? 'faq' : 'all'} onChange={(v) => { setSp(v === 'faq' ? { faq: '1' } : {}); setPage(1) }}
        tabs={[{ value: 'all', label: <span className="inline-flex items-center gap-2"><BookOpen className="h-4 w-4" /> Tüm makaleler</span> }, { value: 'faq', label: <span className="inline-flex items-center gap-2"><CircleHelp className="h-4 w-4" /> SSS</span> }]} />
      <QueryState query={q} empty={(d) => d.items.length === 0 && <div className="card"><EmptyState title="Makale bulunamadı" description="Aradığınızı bulamadıysanız destek talebi açabilirsiniz." action={<Link to="/tickets/new" className="btn-primary">Talep aç</Link>} /></div>}>
        {(d) => (
          <>
            <div className="stagger grid gap-4 md:grid-cols-2 xl:grid-cols-3">
              {d.items.map((a, i) => (
                <Link key={a.id} to={`/kb/${a.id}`} data-reveal className={cn('card card-hover flex flex-col border-t-4 p-5', i === 0 && page === 1 && 'md:col-span-2 md:p-8')} style={{ borderTopColor: a.categoryColor ?? 'var(--primary)' }}>
                  <div className="flex items-center justify-between gap-2">{a.categoryName && <ColorDot color={a.categoryColor ?? '#94a3b8'} label={a.categoryName} />}<div className="flex gap-1">{a.isFaq && <Badge tone="violet">SSS</Badge>}{!a.isPublished && <Badge tone="amber">Taslak</Badge>}</div></div>
                  <h3 className={cn('mt-3 font-display font-semibold text-fg', i === 0 && page === 1 && 'text-2xl')}>{a.title}</h3>
                  <p className="mt-1 line-clamp-2 flex-1 text-sm muted">{a.summary}</p>
                  <div className="mt-4 flex items-center gap-4 text-xs muted"><span className="inline-flex items-center gap-1"><Eye className="h-3.5 w-3.5" />{a.views}</span><span className="inline-flex items-center gap-1"><ThumbsUp className="h-3.5 w-3.5" />{a.helpfulCount}</span><span className="ml-auto">{fmt.relative(a.updatedAt)}</span></div>
                </Link>
              ))}
            </div>
            <div className="card mt-4"><Pagination page={d.page} totalPages={d.totalPages} total={d.totalCount} onPage={setPage} /></div>
          </>
        )}
      </QueryState>
      {editor && <ArticleEditor open={editor} onClose={() => setEditor(false)} />}
    </div>
  )
}
