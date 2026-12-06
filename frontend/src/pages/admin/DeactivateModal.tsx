import { useMutation, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { toast } from 'sonner'
import { Field, Modal, QueryState, Spinner, UserPicker } from '@/components/ui'
import { api, errorMessage } from '@/lib/api'

export interface HandoverPreview {
  openTickets: number; openTasks: number; ownedProjects: number; pendingApprovals: number; assignedSubmissions: number
  directReports: number; managedDepartments: number; managedStores: number; assignedAssets: number; transferable: number
}

const ROWS: [keyof HandoverPreview, string][] = [
  ['openTickets', 'Açık destek talebi'], ['openTasks', 'Açık görev'], ['ownedProjects', 'Sahibi olduğu proje'],
  ['pendingApprovals', 'Bekleyen onay'], ['assignedSubmissions', 'Üzerindeki başvuru'], ['directReports', 'Doğrudan bağlı çalışan'],
  ['managedDepartments', 'Yönettiği departman'], ['managedStores', 'Yönettiği mağaza'],
]

/** Hesabı devre dışı bırakır; açık iş ve sorumlulukların kime devredileceği seçilir (devredilecek kayıt varsa zorunlu). */
export function DeactivateModal({ userId, name, onClose, onDone }: { userId: string; name: string; onClose: () => void; onDone: () => void }) {
  const [reason, setReason] = useState('')
  const [successor, setSuccessor] = useState<{ id: string; fullName: string } | null>(null)
  const preview = useQuery({ queryKey: ['handover', userId], queryFn: () => api.get<HandoverPreview>(`/users/${userId}/handover`) })
  const p = preview.data
  const needSuccessor = (p?.transferable ?? 0) > 0
  const go = useMutation({
    mutationFn: () => api.post(`/users/${userId}/deactivate`, { reason: reason.trim(), handoverToUserId: successor?.id ?? null }),
    onSuccess: () => { toast.success('Hesap devre dışı bırakıldı.'); onDone() },
    onError: (e) => toast.error(errorMessage(e)),
  })
  const ready = reason.trim().length > 0 && !!p && (!needSuccessor || !!successor)

  return (
    <Modal open onClose={onClose} title={`${name} hesabını devre dışı bırak`} size="md"
      footer={<><button className="btn-secondary" onClick={onClose}>Vazgeç</button>
        <button className="btn-primary bg-red-600 hover:bg-red-700" disabled={!ready || go.isPending} onClick={() => go.mutate()}>{go.isPending && <Spinner />} Devre dışı bırak</button></>}>
      <p className="text-sm">Kullanıcı sisteme giriş yapamayacak; açık oturumları, passkey kayıtları ve şifreli mesaj cihazları kapatılacak.</p>
      <QueryState query={preview}>
        {(p) => (
          <div className="mt-4 space-y-4">
            {needSuccessor ? (
              <div className="rounded-lg border border-amber-300 bg-amber-50 p-3 text-sm dark:border-amber-400/30 dark:bg-amber-400/10">
                <p className="mb-2 font-medium">Devredilecek kayıtlar</p>
                <ul className="grid grid-cols-1 gap-x-4 gap-y-1 sm:grid-cols-2">
                  {ROWS.filter(([k]) => p[k] > 0).map(([k, label]) => <li key={k} className="flex justify-between gap-2"><span>{label}</span><b>{p[k]}</b></li>)}
                </ul>
              </div>
            ) : <p className="text-sm muted">Devredilecek açık iş ya da sorumluluk yok.</p>}
            {needSuccessor && (
              <Field label="Devralacak kişi" required help="Yukarıdaki kayıtlar bu kişiye aktarılır; hiçbir kayıt silinmez.">
                <UserPicker value={successor} onChange={setSuccessor} placeholder="Devralacak çalışanı ara…" invalid={!successor} />
              </Field>
            )}
            {p.assignedAssets > 0 && <p className="text-sm"><b>{p.assignedAssets}</b> zimmetli cihaz devredilmez: IT'ye iade bildirimi gider.</p>}
            <Field label="Gerekçe" required>
              <textarea className="input min-h-20" value={reason} onChange={(e) => setReason(e.target.value)} placeholder="ör. İşten ayrılış (istifa)" />
            </Field>
          </div>
        )}
      </QueryState>
    </Modal>
  )
}
