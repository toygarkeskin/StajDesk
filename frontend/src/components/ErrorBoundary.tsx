import { AlertTriangle, RotateCw } from 'lucide-react'
import { Component, type ReactNode } from 'react'
import { useLocation } from 'react-router-dom'

interface Props { resetKey: string; children: ReactNode }

interface State { failed: boolean; key: string }

class Boundary extends Component<Props, State> {
  state: State = { failed: false, key: this.props.resetKey }
  static getDerivedStateFromError() { return { failed: true } }
  // Kullanıcı menüden başka sayfaya geçince hata ekranı takılı kalmasın
  static getDerivedStateFromProps(props: Props, state: State) { return props.resetKey === state.key ? null : { failed: false, key: props.resetKey } }
  render() {
    if (!this.state.failed) return this.props.children
    return (
      <div role="alert" className="card mx-auto mt-10 flex max-w-md flex-col items-center p-10 text-center">
        <span className="grid h-12 w-12 place-items-center rounded-2xl bg-danger/14 text-danger-fg"><AlertTriangle className="h-5 w-5" /></span>
        <h2 className="mt-4 text-xl font-bold">Bu sayfa açılamadı</h2>
        <p className="mt-1 text-sm muted">Portal güncellenmiş ya da bağlantı kesilmiş olabilir. Sayfayı yenilemek genellikle sorunu giderir.</p>
        <button className="btn-primary mt-5" onClick={() => window.location.reload()}><RotateCw className="h-4 w-4" /> Sayfayı yenile</button>
      </div>
    )
  }
}

/** Bir ekran çökerse ya da dosyası indirilemezse boş sayfa yerine açıklama ve yenileme düğmesi gösterir. */
export function ErrorBoundary({ children }: { children: ReactNode }) {
  return <Boundary resetKey={useLocation().pathname}>{children}</Boundary>
}
