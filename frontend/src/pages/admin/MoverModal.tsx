import { useState } from 'react'
import { Field, Modal, Spinner, UserPicker } from '@/components/ui'
import { roleLabel } from '@/lib/format'

export interface MoverPreview {
  departmentChanges: boolean; rolesToRemove: string[]; managedDepartments: number; departmentReports: number; pendingApprovals: number
  transferable: number; needsConfirmation: boolean
}

/** Departman değişirken: kalkacak roller ve devredilecek sorumluluklar gösterilir; devredilecek varsa devralan zorunludur. */
export function MoverModal({ name, preview: p, pending, onCancel, onConfirm }: { name: string; preview: MoverPreview; pending: boolean; onCancel: () => void; onConfirm: (handoverTo: string | null) => void }) {
  const [successor, setSuccessor] = useState<{ id: string; fullName: string } | null>(null)
  const need = p.transferable > 0
  return (
    <Modal open onClose={onCancel} title={`${name} departmanı değişiyor`} size="md"
      footer={<><button className="btn-secondary" onClick={onCancel}>Vazgeç</button>
        <button className="btn-primary" disabled={pending || (need && !successor)} onClick={() => onConfirm(successor?.id ?? null)}>{pending && <Spinner />} Onayla ve kaydet</button></>}>
      <div className="space-y-4 text-sm">
        <p>Eski departmana bağlı yetkiler yeni departmana taşınmaz. Kaydetmeden önce sonuçları gözden geçirin.</p>
        {p.rolesToRemove.length > 0 && (
          <div className="rounded-lg border border-amber-300 bg-amber-50 p-3 dark:border-amber-400/30 dark:bg-amber-400/10">
            <p className="mb-1 font-medium">Kaldırılacak roller</p>
            <p>{p.rolesToRemove.map((r) => roleLabel[r] ?? r).join(', ')}</p>
            <p className="mt-1 muted">Gerekirse yeni departmanda “Roller ve yetki” sekmesinden yeniden atayabilirsiniz. Çalışan ve kurum geneli roller değişmez.</p>
          </div>
        )}
        {need && (
          <>
            <div className="rounded-lg border border-amber-300 bg-amber-50 p-3 dark:border-amber-400/30 dark:bg-amber-400/10">
              <p className="mb-1 font-medium">Devredilecek sorumluluklar</p>
              <ul className="space-y-1">
                {p.managedDepartments > 0 && <li className="flex justify-between"><span>Eski departmanın müdürlüğü</span><b>{p.managedDepartments}</b></li>}
                {p.departmentReports > 0 && <li className="flex justify-between"><span>Eski departmandaki bağlı çalışan</span><b>{p.departmentReports}</b></li>}
                {p.pendingApprovals > 0 && <li className="flex justify-between"><span>Bekleyen onay</span><b>{p.pendingApprovals}</b></li>}
              </ul>
            </div>
            <Field label="Devralacak kişi" required help="Yukarıdaki sorumluluklar bu kişiye aktarılır; hiçbir kayıt silinmez.">
              <UserPicker value={successor} onChange={setSuccessor} placeholder="Devralacak çalışanı ara…" invalid={!successor} />
            </Field>
          </>
        )}
      </div>
    </Modal>
  )
}
