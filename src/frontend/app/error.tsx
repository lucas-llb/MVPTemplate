"use client";

type ErrorPageProps = {
  error: Error & { digest?: string };
  reset: () => void;
};

export default function ErrorPage({ reset }: ErrorPageProps) {
  return (
    <main className="page-shell error-state" role="alert">
      <p className="eyebrow">Webapp template</p>
      <h1>Backend unavailable</h1>
      <p>We could not load the backend message. Try again.</p>
      <button type="button" onClick={reset}>
        Try again
      </button>
    </main>
  );
}
