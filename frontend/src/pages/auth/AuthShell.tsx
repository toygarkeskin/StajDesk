import type { ReactNode } from 'react'
import { Logo } from '@/components/layout'

const YEAR = new Date().getFullYear()

/** Giriş ailesi için bölünmüş ekran: solda editoryal pano ve hafif hareketli geometri, sağda form. */
export function AuthShell({ headline, lead, points, children }: { headline: ReactNode; lead: string; points?: { icon: ReactNode; text: string }[]; children: ReactNode }) {
  return (
    <div className="workspace-bg grid min-h-screen lg:grid-cols-[1.1fr_1fr]">
      <aside className="hidden p-3 lg:block">
        <div className="card-ink sticky top-3 flex h-[calc(100vh-1.5rem)] flex-col overflow-hidden p-10 xl:p-14">
          <div aria-hidden className="pointer-events-none absolute inset-0 overflow-hidden">
            <div className="dot-grid absolute inset-0 text-white/40 [mask-image:linear-gradient(200deg,#000,transparent_60%)]" />
            <div className="float-a absolute top-[12%] right-[10%] h-44 w-44 rounded-[48px_48px_48px_12px] bg-[#5b5ce2]" />
            <div className="float-b absolute top-[26%] right-[24%] h-28 w-28 rounded-full border-[14px] border-[#53d9bd]" />
            <div className="float-a absolute top-[9%] right-[38%] h-10 w-10 rounded-xl bg-[#ffb45b]" />
          </div>
          <div className="relative"><Logo light /></div>
          <div className="relative mt-auto max-w-lg">
            <h1 className="text-[44px] leading-[1.04] font-bold xl:text-[56px]">{headline}</h1>
            <p className="mt-5 max-w-md text-base leading-7 muted">{lead}</p>
            {points && (
              <ul className="stagger mt-8 border-t border-white/12">
                {points.map((p) => (
                  <li key={p.text} className="flex items-center gap-3 border-b border-white/12 py-3 text-sm">
                    <span className="grid h-8 w-8 shrink-0 place-items-center rounded-xl bg-white/10 text-[#53d9bd]">{p.icon}</span>{p.text}
                  </li>
                ))}
              </ul>
            )}
          </div>
          <div className="relative mt-8 text-xs muted">© {YEAR} Devoplus</div>
        </div>
      </aside>
      <main className="flex min-w-0 flex-col justify-center px-5 py-10 sm:px-12">
        <div className="mx-auto w-full max-w-sm animate-page">{children}</div>
      </main>
    </div>
  )
}
