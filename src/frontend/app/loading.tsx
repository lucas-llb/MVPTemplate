export default function Loading() {
  return (
    <main className="page-shell loading-state" aria-busy="true">
      <p className="eyebrow">Webapp template</p>
      <h1>Loading</h1>
      <p role="status" aria-live="polite" aria-busy="true">
        Loading backend message…
      </p>
    </main>
  );
}
