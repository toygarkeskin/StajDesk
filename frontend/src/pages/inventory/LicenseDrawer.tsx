import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { toast } from 'sonner'
import { Drawer, Field, Spinner } from '@/components/ui'
import { api, ApiError, errorMessage } from '@/lib/api'
import type { License } from '@/lib/types'

/** Yazılım lisansı ekleme ve düzenleme. Lisans adedi, kurulu cihaz sayısının altına inemez (sunucu denetler). */
export function LicenseDrawer({ license, onClose }: { license?: License; onClose: () => void }) {
  const qc = useQueryClient()
  const [v, setV] = useState({
    name: license?.name ?? '', vendor: license?.vendor ?? '', version: license?.version ?? '', seats: license?.seats.toString() ?? '1',
    expiresAt: license?.expiresAt ?? '', cost: license?.cost?.toString() ?? '', notes: license?.notes ?? '',
  })
  const set = (k: keyof typeof v) => (e: { target: { value: string } }) => setV({ ...v, [k]: e.target.value })
  const save = useMutation({
    mutationFn: () => {
      const body = { ...v, seats: Number(v.seats), expiresAt: v.expiresAt || null, cost: v.cost === '' ? null : Number(v.cost) }
      return license ? api.put(`/licenses/${license.id}`, body) : api.post('/licenses', body)
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['licenses'] })
      toast.success(license ? 'Lisans güncellendi.' : 'Lisans eklendi.')
      onClose()
    },
    onError: (e) => toast.error(errorMessage(e)),
  })
  const errors = save.error instanceof ApiError ? save.error.errors : undefined
  return (
    <Drawer open onClose={onClose} title={license ? 'Lisansı düzenle' : 'Yeni lisans'}
      footer={<><button className="btn-secondary" onClick={onClose}>Vazgeç</button><button className="btn-primary" disabled={!v.name.trim() || !(Number(v.seats) >= 1) || save.isPending} onClick={() => save.mutate()}>{save.isPending && <Spinner />} Kaydet</button></>}>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label="Yazılım adı" required error={errors?.name?.[0]} className="sm:col-span-2"><input className="input" maxLength={150} value={v.name} onChange={set('name')} /></Field>
        <Field label="Üretici"><input className="input" value={v.vendor} onChange={set('vendor')} /></Field>
        <Field label="Sürüm"><input className="input" value={v.version} onChange={set('version')} /></Field>
        <Field label="Lisans adedi" required error={errors?.seats?.[0]} help={license ? `${license.used} cihazda kurulu` : undefined}><input type="number" min={1} step={1} className="input" value={v.seats} onChange={set('seats')} /></Field>
        <Field label="Bitiş tarihi"><input type="date" className="input" value={v.expiresAt} onChange={set('expiresAt')} /></Field>
        <Field label="Maliyet (₺)"><input type="number" min={0} step="0.01" className="input" value={v.cost} onChange={set('cost')} /></Field>
        <Field label="Notlar" className="sm:col-span-2"><textarea className="input" rows={3} value={v.notes} onChange={set('notes')} /></Field>
      </div>
    </Drawer>
  )
}
