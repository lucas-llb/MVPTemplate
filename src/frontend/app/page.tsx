import { BACKEND_UNAVAILABLE_MESSAGE, getHelloMessage } from "../lib/api";
import { getRuntimeAppConfig } from "../lib/runtime-config";

export const dynamic = "force-dynamic";

export default async function Home() {
  const message = await getHelloMessage();
  const isUnavailable = message === BACKEND_UNAVAILABLE_MESSAGE;
  const { name } = getRuntimeAppConfig();

  return (
    <main className="page-shell">
      <header className="page-header">
        <p className="eyebrow">Webapp template</p>
        <h1>{name}</h1>
      </header>
      <section className="status-card" aria-labelledby="backend-status-heading">
        <h2 id="backend-status-heading">Backend status</h2>
        <p
          className={`backend-message ${isUnavailable ? "backend-message--error" : "backend-message--success"}`}
          data-testid="backend-message"
          role="status"
          aria-live="polite"
        >
          {message}
        </p>
      </section>
    </main>
  );
}
