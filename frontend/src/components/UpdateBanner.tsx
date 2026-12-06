import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { toast } from 'sonner'
import {
  clearAttempt, DISMISSED_KEY, fetchRemoteVersion, MIN_CHECK_INTERVAL_MS, navigation, POLL_INTERVAL_MS, readDismissed, shouldOffer, startUpdate, verifyAfterReload, writeDismissed,
  type RemoteVersion,
} from '@/lib/updateCheck'
import { hasUnsavedChanges } from '@/lib/unsaved'
import { APP_VERSION, withV } from '@/lib/version'
import { useConfirm } from './confirm'

/**
 * Yeni istemci sürümü bildirimi: ekranın en üstünde, tam genişlikte ince bir şerit.
 * Yalnızca yayımlanmış sürüm çalışandan KESİN yeniyse ve kullanıcı o sürüme "Hayır" dememişse görünür.
 *  - Evet: kaydedilmemiş veri varsa önce onay istenir; sonra sayfa yenilenir ve yeni sürümün yüklendiği doğrulanır
 *          (en fazla 2 deneme, sonsuz yenileme döngüsü yok). Veritabanı, API ya da sunucu dağıtımıyla ilgisi yoktur.
 *  - Hayır: bildirim kapanır, o sürüm hatırlanır (diğer sekmelerde de kapanır); daha yeni bir sürümde yeniden çıkar.
 * Kontrol: açılışta, sekmeye dönüşte (en az 5 dk arayla) ve 30 dk'da bir. Ağ hatası sessizce yok sayılır.
 */
export function UpdateBanner() {
  const confirm = useConfirm()
  const [remote, setRemote] = useState<RemoteVersion | null>(null)
  // Yenilemeden sonra doğrulama sonucu: yalnızca bir kez, saf okuma (depoyu değiştirmez)
  const boot = useMemo(() => verifyAfterReload(APP_VERSION), [])
  const [dismissed, setDismissed] = useState<string | null>(() => boot.failed ?? readDismissed())
  const bar = useRef<HTMLDivElement>(null)
  const lastCheck = useRef(0)

  const check = useCallback((force = false) => {
    if (!force && Date.now() - lastCheck.current < MIN_CHECK_INTERVAL_MS) return
    lastCheck.current = Date.now()
    void fetchRemoteVersion().then((r) => { if (r) setRemote(r) })
  }, [])

  useEffect(() => {
    if (boot.updatedTo) { toast.success(`Sistem ${withV(boot.updatedTo)} sürümüne güncellendi.`); clearAttempt() }
    if (boot.failed) {
      toast.error('Güncelleme yüklenemedi. Sayfayı Ctrl+F5 ile yenilemeyi deneyin; sorun sürerse yöneticinize bildirin.')
      writeDismissed(boot.failed)
      clearAttempt()
    }
    check(true)
    const onVisible = () => { if (document.visibilityState === 'visible') check() }
    const onStorage = (e: StorageEvent) => { if (e.key === DISMISSED_KEY) setDismissed(e.newValue) } // başka sekmede "Hayır" denmiş
    document.addEventListener('visibilitychange', onVisible)
    window.addEventListener('storage', onStorage)
    const timer = setInterval(() => check(true), POLL_INTERVAL_MS)
    return () => {
      document.removeEventListener('visibilitychange', onVisible)
      window.removeEventListener('storage', onStorage)
      clearInterval(timer)
    }
  }, [boot, check])

  const offer = remote !== null && shouldOffer(APP_VERSION, remote.version, dismissed)

  // Şerit yüksekliği (dar ekranda metin sarılınca değişir) CSS değişkeniyle menü, üst çubuk ve içeriğe aktarılır:
  // şerit içeriğin üzerine binmez, hepsi şeridin altından başlar.
  useEffect(() => {
    const root = document.documentElement
    const el = bar.current
    if (!offer || !el) { root.style.removeProperty('--banner-h'); return }
    const set = () => root.style.setProperty('--banner-h', `${el.getBoundingClientRect().height}px`)
    set()
    const ro = new ResizeObserver(set)
    ro.observe(el)
    return () => { ro.disconnect(); root.style.removeProperty('--banner-h') }
  }, [offer])

  if (!offer || !remote) return null

  const decline = () => {
    writeDismissed(remote.version)
    setDismissed(remote.version)
  }

  const accept = async () => {
    if (hasUnsavedChanges()) {
      const ok = await confirm({
        title: 'Kaydedilmemiş değişiklikleriniz var',
        message: 'Şimdi güncellerseniz bu sayfada yazdıklarınız kaybolur. Yine de güncellemek istiyor musunuz?',
        confirmText: 'Kaydetmeden güncelle',
        danger: true,
      })
      if (ok === false) return
    }
    const step = startUpdate(remote.version)
    if (step === 'give-up') {
      toast.error('Güncelleme yüklenemedi. Sayfayı Ctrl+F5 ile yenilemeyi deneyin.')
      decline()
      return
    }
    if (step === 'reload-bust') {
      // Önceki yenileme eski önbellekten döndüyse adrese sürüm parametresi ekleyerek yeniden iste
      const url = new URL(window.location.href)
      url.searchParams.set('_v', remote.version)
      navigation.replace(url.toString())
    } else {
      navigation.reload()
    }
  }

  return (
    <div ref={bar} role="status" aria-live="polite" data-testid="update-banner"
      className="fixed inset-x-0 top-0 z-40 flex flex-wrap items-center justify-between gap-x-4 gap-y-2 border-b border-ink-200 bg-white px-4 py-2 text-sm dark:border-line dark:bg-ink-850 sm:px-6">
      <span aria-hidden className="hairline" />
      <p className="min-w-0 font-medium text-ink-900 dark:text-white">Sistem güncellendi! Güncellemek ister misiniz?</p>
      <div className="ml-auto flex shrink-0 items-center gap-2">
        <button type="button" className="btn-primary btn-sm" onClick={accept}>Evet</button>
        <button type="button" className="btn-secondary btn-sm" onClick={decline}>Hayır</button>
      </div>
    </div>
  )
}
