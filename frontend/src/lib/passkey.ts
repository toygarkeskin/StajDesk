import { api } from './api'
import type { AuthResponse } from './types'

/**
 * WebAuthn (passkey) istemcisi. Biyometrik/PIN doğrulaması cihazın kendisinde yapılır; sunucuya yalnızca açık anahtar ve imza gider.
 * Sunucu seçenekleri base64url dizgileri taşır; tarayıcı API'si ArrayBuffer ister, bu yüzden iki yönlü dönüşüm gerekir.
 */
export const passkeySupported = () => typeof window !== 'undefined' && !!window.PublicKeyCredential && !!navigator.credentials

export function b64uToBuf(s: string): ArrayBuffer {
  const b64 = s.replace(/-/g, '+').replace(/_/g, '/').padEnd(Math.ceil(s.length / 4) * 4, '=')
  const bin = atob(b64)
  const out = new Uint8Array(bin.length)
  for (let i = 0; i < bin.length; i++) out[i] = bin.charCodeAt(i)
  return out.buffer
}

export function bufToB64u(buf: ArrayBuffer | null | undefined): string | null {
  if (!buf) return null
  let bin = ''
  for (const b of new Uint8Array(buf)) bin += String.fromCharCode(b)
  return btoa(bin).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '')
}

interface Descriptor { id: string; type: 'public-key'; transports?: AuthenticatorTransport[] }
interface CreationJson {
  challenge: string; rp: PublicKeyCredentialRpEntity; user: { id: string; name: string; displayName: string }
  pubKeyCredParams: { type: string; alg: number | string }[]; timeout?: number; excludeCredentials?: Descriptor[]
  authenticatorSelection?: AuthenticatorSelectionCriteria; attestation?: AttestationConveyancePreference
}
interface RequestJson { challenge: string; timeout?: number; rpId?: string; allowCredentials?: Descriptor[]; userVerification?: UserVerificationRequirement }
interface Begin<T> { challengeId: string; options: T }

/**
 * Sunucu (Fido2NetLib + JSON enum dönüşümü) algoritmaları ad olarak ("ES256") gönderir; tarayıcı API'si sayısal COSE kimliği ister.
 * Ad olarak verilirse tarayıcı değeri 0'a çevirir, hiçbir algoritma desteklenmez ve kayıt `NotAllowedError` ile düşer.
 */
const COSE_ALG: Record<string, number> = {
  EdDSA: -8, ES256: -7, ES384: -35, ES512: -36, RS256: -257, RS384: -258, RS512: -259, PS256: -37, PS384: -38, PS512: -39,
}
export function toCoseParams(params: { type: string; alg: number | string }[]): PublicKeyCredentialParameters[] {
  return params
    .map((p) => ({ type: 'public-key' as const, alg: typeof p.alg === 'number' ? p.alg : COSE_ALG[p.alg] }))
    .filter((p) => Number.isInteger(p.alg))
}

const toDescriptor =(d: Descriptor): PublicKeyCredentialDescriptor => ({ ...d, id: b64uToBuf(d.id) })

/** Kullanıcı kendi iptal ettiğinde (ya da cihaz desteklemediğinde) hata mesajını sadeleştirir. */
export function passkeyErrorMessage(e: unknown): string {
  if (e instanceof DOMException) {
    if (e.name === 'NotAllowedError') return 'Passkey işlemi iptal edildi ya da süresi doldu.'
    if (e.name === 'InvalidStateError') return 'Bu cihazdaki passkey zaten kayıtlı.'
    if (e.name === 'SecurityError') return 'Passkey bu adres üzerinde kullanılamaz (HTTPS ya da localhost gerekir).'
  }
  return e instanceof Error ? e.message : 'Passkey işlemi başarısız oldu.'
}

/** Yeni passkey eklemek mevcut parolayı ister; yanlışsa sunucu `currentPassword` alan hatası döner. */
export async function registerPasskey(name: string, currentPassword: string) {
  const { challengeId, options } = await api.post<Begin<CreationJson>>('/passkeys/register/options', { currentPassword })
  const cred = (await navigator.credentials.create({
    publicKey: {
      ...options,
      challenge: b64uToBuf(options.challenge),
      user: { ...options.user, id: b64uToBuf(options.user.id) },
      pubKeyCredParams: toCoseParams(options.pubKeyCredParams),
      excludeCredentials: options.excludeCredentials?.map(toDescriptor),
    },
  })) as PublicKeyCredential | null
  if (!cred) throw new Error('Passkey oluşturulamadı.')
  const r = cred.response as AuthenticatorAttestationResponse
  return api.post('/passkeys/register', {
    challengeId, name,
    response: {
      id: cred.id, rawId: bufToB64u(cred.rawId), type: 'public-key', clientExtensionResults: cred.getClientExtensionResults(),
      response: { attestationObject: bufToB64u(r.attestationObject), clientDataJSON: bufToB64u(r.clientDataJSON), transports: r.getTransports?.() ?? [] },
    },
  })
}

export async function loginWithPasskey(): Promise<AuthResponse> {
  const { challengeId, options } = await api.post<Begin<RequestJson>>('/auth/passkey/options')
  const cred = (await navigator.credentials.get({
    publicKey: { ...options, challenge: b64uToBuf(options.challenge), allowCredentials: options.allowCredentials?.map(toDescriptor) },
  })) as PublicKeyCredential | null
  if (!cred) throw new Error('Passkey ile giriş yapılamadı.')
  const r = cred.response as AuthenticatorAssertionResponse
  return api.post<AuthResponse>('/auth/passkey/login', {
    challengeId,
    response: {
      id: cred.id, rawId: bufToB64u(cred.rawId), type: 'public-key', clientExtensionResults: cred.getClientExtensionResults(),
      response: { authenticatorData: bufToB64u(r.authenticatorData), clientDataJSON: bufToB64u(r.clientDataJSON), signature: bufToB64u(r.signature), userHandle: bufToB64u(r.userHandle) },
    },
  })
}
