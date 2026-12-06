/** Exibido enquanto o módulo da rota acessada diretamente (recarga, link) é baixado. */
export function RouteLoading() {
  return (
    <div role="status" className="grid min-h-svh place-items-center text-sm text-muted-foreground">
      Carregando…
    </div>
  )
}
