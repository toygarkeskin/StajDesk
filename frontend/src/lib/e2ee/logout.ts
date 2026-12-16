import { api } from '../api'
import { idbKV, type KV } from './engine'

/** Bu tarayıcıda kullanıcıya ait şifreli mesaj cihazı var mı? IndexedDB yoksa ya da okunamazsa yok sayılır (çıkış engellenmez). */
export async function hasLocalDevice(userId: string, kv?: KV): Promise<boolean> {
  try {
    if (!kv && typeof indexedDB === 'undefined') return false
    return !!(await (kv ?? idbKV(userId)).get<string>('deviceId'))
  } catch {
    return false
  }
}

/** Ortak bilgisayarda çıkış: cihazı sunucudan kaldırır, anahtarları ve çözülmüş mesaj geçmişini siler. Geri alınamaz. */
export async function forgetLocalDevice(userId: string, kv: KV = idbKV(userId)) {
  const deviceId = await kv.get<string>('deviceId')
  // Sunucuya ulaşılamasa da yerel veri silinir; cihaz Güvenlik panelinden sonra da kaldırılabilir.
  if (deviceId) await api.del(`/e2ee/devices/${deviceId}`).catch(() => {})
  await kv.clear()
}
