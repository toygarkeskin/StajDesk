import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ArrowLeft, Eye, LifeBuoy, Pencil, ThumbsUp, Trash2 } from 'lucide-react'
import { useState } from 'react'
import ReactMarkdown from 'react-markdown'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { toast } from 'sonner'
import { Avatar, Badge, ColorDot, ErrorState, Skeleton } from '@/components/ui'
import { useConfirm } from '@/components/confirm'
import { api } from '@/lib/api'
import { fmt } from '@/lib/format'
import type { Article, ArticleListItem, Paged } from '@/lib/types'
import { useCan } from '@/store/auth'
import { prefersReducedMotion } from '@/lib/motion'
import { ArticleEditor } from './Knowledge'

export default function ArticlePage() {
  const { id } = useParams()
  const nav = useNavigate()
  const qc = useQueryClient()
  const confirm = useConfirm()
  const { can } = useCan()
  const q = useQuery({ queryKey: ['article', id], queryFn: () => api.get<Article>(`/kb/${id}`) })
  const [voted, setVoted] = useState(false)
  const [edit, setEdit] = useState(false)
  const helpful = useMutation({ mutationFn: () => api.post(`/kb/${id}/helpful`), onSuccess: () => { setVoted(true); toast.success('Geri bildiriminiz için teşekkürler!') } })
  const del = useMutation({ mutationFn: () => api.del(`/kb/${id}`), onSuccess: () => { qc.invalidateQueries({ queryKey: ['kb'] }); nav('/kb') } })
  const categoryId = q.data?.categoryId
  const related = useQuery({ queryKey: ['kb', 'related', categoryId], queryFn: () => api.get<Paged<ArticleListItem>>('/kb', { categoryId, page: 1, pageSize: 5 }), enabled: !!categoryId })
  if (q.isLoading) return <Skeleton className="mx-auto h-96 max-w-3xl" />
  if (q.error || !q.data) return <ErrorState error={q.error} onRetry={q.refetch} />
  const a = q.data
  const headings = a.content.split('\n').filter((l) => /^#{2,3} /.test(l)).map((l) => l.replace(/^#+ /, '').replace(/[*`]/g, ''))
  const others = related.data?.items.filter((x) => x.id !== a.id).slice(0, 4) ?? []
  const jump = (i: number) => document.querySelectorAll('article .prose-sd :is(h2, h3)')[i]?.scrollIntoView({ behavior: prefersReducedMotion() ? 'auto' : 'smooth', block: 'start' })
  return (
    <div className="mx-auto max-w-6xl">
      <Link to="/kb" className="mb-4 inline-flex items-center gap-1.5 text-xs font-semibold muted hover:text-primary"><ArrowLeft className="h-4 w-4" /> Bilgi Bankası</Link>
      <div className="grid gap-8 lg:grid-cols-[minmax(0,1fr)_260px] lg:items-start">
      <div className="min-w-0">
      <article className="card !rounded-[28px] p-6 sm:p-10">
        <div className="flex flex-wrap items-center gap-2">{a.categoryName && <ColorDot color={a.categoryColor ?? '#94a3b8'} label={a.categoryName} />}{a.isFaq && <Badge tone="violet">SSS</Badge>}{!a.isPublished && <Badge tone="amber">Taslak</Badge>}</div>
        <h1 className="mt-4 text-3xl leading-[1.15] font-bold sm:text-4xl">{a.title}</h1>
        <p className="mt-2 text-lg muted">{a.summary}</p>
        <div className="mt-5 flex items-center gap-3 border-y border-line py-3 text-xs">
          <Avatar name={a.author.fullName} size={28} /><span><b className="text-fg">{a.author.fullName}</b> · Güncelleme {fmt.date(a.updatedAt)}</span>
          <span className="ml-auto inline-flex items-center gap-1 muted"><Eye className="h-3.5 w-3.5" /> {a.views}</span>
          {can('kb.manage') && <><button className="btn-ghost btn-sm" onClick={() => setEdit(true)}><Pencil className="h-3.5 w-3.5" /> Düzenle</button><button className="btn-ghost btn-sm text-danger-fg" aria-label="Sil" onClick={async () => (await confirm({ title: 'Makaleyi sil', message: 'Makale kalıcı olarak silinecek.', danger: true, confirmText: 'Sil' })) && del.mutate()}><Trash2 className="h-3.5 w-3.5" /></button></>}
        </div>
        <div className="prose-sd mt-6 max-w-[68ch] text-base leading-7 [&_h2]:scroll-mt-24 [&_h3]:scroll-mt-24"><ReactMarkdown>{a.content}</ReactMarkdown></div>
      </article>
      <div className="card-tint mt-4 flex flex-col items-center justify-between gap-3 p-5 sm:flex-row">
        <span className="text-sm">Bu makale işinize yaradı mı?</span>
        <div className="flex gap-2">
          <button className="btn-secondary" disabled={voted || helpful.isPending} onClick={() => helpful.mutate()}><ThumbsUp className="h-4 w-4" /> {voted ? 'Teşekkürler' : `Evet (${a.helpfulCount})`}</button>
          <Link to="/tickets/new" className="btn-primary"><LifeBuoy className="h-4 w-4" /> Hayır, talep aç</Link>
        </div>
      </div>
      </div>
      <aside className="space-y-4 lg:sticky lg:top-24">
        {headings.length > 0 && (
          <nav className="card-flat p-4" aria-label="İçindekiler">
            <h2 className="eyebrow mb-2">İçindekiler</h2>
            <ol className="space-y-1">{headings.map((h, i) => <li key={`${h}-${i}`}><button type="button" onClick={() => jump(i)} className="w-full cursor-pointer border-l-2 border-line py-1 pl-3 text-left text-sm muted hover:border-primary hover:text-primary">{h}</button></li>)}</ol>
          </nav>
        )}
        {others.length > 0 && (
          <div className="card-flat p-4">
            <h2 className="eyebrow mb-2">İlgili makaleler</h2>
            <ul className="space-y-2">{others.map((o) => <li key={o.id}><Link to={`/kb/${o.id}`} className="block rounded-xl bg-surface p-3 text-sm font-semibold transition-transform hover:translate-x-1">{o.title}</Link></li>)}</ul>
          </div>
        )}
      </aside>
      </div>
      {edit && <ArticleEditor article={a} open={edit} onClose={() => setEdit(false)} />}
    </div>
  )
}
