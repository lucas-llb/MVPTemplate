interface HelloResponse {
  message: string;
}

const BACKEND_URL = process.env.BACKEND_URL ?? "http://localhost:5000";

async function getHelloMessage(): Promise<string> {
  try {
    const res = await fetch(`${BACKEND_URL}/api/hello`, {
      cache: "no-store",
    });
    if (!res.ok) throw new Error(`HTTP ${res.status}`);
    const data: HelloResponse = await res.json();
    return data.message;
  } catch {
    return "Backend unavailable";
  }
}

export default async function Home() {
  const message = await getHelloMessage();

  return (
    <main style={{ fontFamily: "sans-serif", padding: "2rem" }}>
      <h1>MvpTemplate</h1>
      <p data-testid="backend-message">{message}</p>
    </main>
  );
}
