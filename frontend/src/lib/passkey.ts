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
  pubKeyCredParams: PublicKeyCredentialParameters[]; timeout?: number; excludeCredentials?: Descriptor[]
  authenticatorSelection?: AuthenticatorSelectionCriteria; attestation?: AttestationConveyancePreference
}
interface RequestJson { challenge: string; timeout?: number; rpId?: string; allowCredentials?: Descriptor[]; userVerification?: UserVerificationRequirement }
interface Begin<T> { challengeId: string; options: T }

const toDescriptor = (d: Descriptor): PublicKeyCredentialDescriptor => ({ ...d, id: b64uToBuf(d.id) })

/** Kullanıcı kendi iptal ettiğinde (ya da cihaz desteklemediğinde) hata mesajını sadeleştirir. */
export function passkeyErrorMessage(e: unknown): string {
  if (e instanceof DOMException) {
    if (e.name === 'NotAllowedError') return 'Passkey işlemi iptal edildi ya da süresi doldu.'
    if (e.name === 'InvalidStateError') return 'Bu cihazdaki passkey zaten kayıtlı.'
    if (e.name === 'SecurityError') return 'Passkey bu adres üzerinde kullanılamaz (HTTPS ya da localhost gerekir).'
  }
  return e instanceof Error ? e.message : 'Passkey işlemi başarısız oldu.'
}

export async function registerPasskey(name: string) {
  const { challengeId, options } = await api.post<Begin<CreationJson>>('/passkeys/register/options')
  const cred = (await navigator.credentials.create({
    publicKey: {
      ...options,
      challenge: b64uToBuf(options.challenge),
      user: { ...options.user, id: b64uToBuf(options.user.id) },
      excludeCredentials: options.excludeCredentials?.map(toDescriptor),
    },
  })) as PublicKeyCredential | null
  if (!cred) throw new Error('Passkey oluşturulamadı.')
  const r = cred.response as AuthenticatorAttestationResponse
  return api.post('/passkeys/register', {
    challengeId, name,
    response: { id: cred.id, rawId: bufToB64u(cred.rawId), type: 'public-key', response: { attestationObject: bufToB64u(r.attestationObject), clientDataJSON: bufToB64u(r.clientDataJSON) } },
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
      id: cred.id, rawId: bufToB64u(cred.rawId), type: 'public-key',
      response: { authenticatorData: bufToB64u(r.authenticatorData), clientDataJSON: bufToB64u(r.clientDataJSON), signature: bufToB64u(r.signature), userHandle: bufToB64u(r.userHandle) },
    },
  })
}
