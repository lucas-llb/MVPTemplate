/**
 * Tests for the getHelloMessage fetch logic inside page.tsx.
 *
 * Strategy: import the real Home component (no jest.mock on the module),
 * stub global.fetch at the test level, call the component as an async
 * function, and assert on the resolved JSX tree via its props.
 *
 * This covers:
 *   - AC-06: index page displays message returned by the backend API
 *   - Happy path: fetch resolves with valid JSON
 *   - Error path: fetch rejects (network failure) → fallback "Backend unavailable"
 *   - Error path: backend returns non-2xx → fallback "Backend unavailable"
 */

// Restore modules between tests so BACKEND_URL env var changes take effect.
beforeEach(() => {
  jest.resetModules();
});

afterEach(() => {
  jest.restoreAllMocks();
  delete process.env.BACKEND_URL;
});

function makeFetchOk(message: string): jest.Mock {
  return jest.fn().mockResolvedValue({
    ok: true,
    json: jest.fn().mockResolvedValue({ message }),
  });
}

function makeFetchHttpError(status: number): jest.Mock {
  return jest.fn().mockResolvedValue({
    ok: false,
    status,
    json: jest.fn(),
  });
}

function makeFetchNetworkError(): jest.Mock {
  return jest.fn().mockRejectedValue(new Error("Network failure"));
}

describe("getHelloMessage (via Home component)", () => {
  it("returns the message from the backend when fetch succeeds", async () => {
    global.fetch = makeFetchOk("Hello from Backend");

    const { default: Home } = await import("../app/page");
    const element = await Home();

    // The rendered <p> holds the resolved message
    const p = (element as React.ReactElement<{ children: React.ReactNode[] }>)
      .props.children as React.ReactElement[];
    const pTag = p.find(
      (c): c is React.ReactElement =>
        typeof c === "object" && c !== null && (c as React.ReactElement).props?.["data-testid"] === "backend-message"
    );
    expect(pTag).toBeDefined();
    expect(pTag!.props.children).toBe("Hello from Backend");
  });

  it("calls fetch with the correct URL using default BACKEND_URL", async () => {
    global.fetch = makeFetchOk("Hello from Backend");

    const { default: Home } = await import("../app/page");
    await Home();

    expect(global.fetch).toHaveBeenCalledWith(
      "http://localhost:5000/api/hello",
      { cache: "no-store" }
    );
  });

  it("calls fetch with BACKEND_URL from environment variable when set", async () => {
    process.env.BACKEND_URL = "http://backend:8080";
    global.fetch = makeFetchOk("Hello from Backend");

    const { default: Home } = await import("../app/page");
    await Home();

    expect(global.fetch).toHaveBeenCalledWith(
      "http://backend:8080/api/hello",
      { cache: "no-store" }
    );
  });

  it("returns 'Backend unavailable' when fetch rejects (network error)", async () => {
    global.fetch = makeFetchNetworkError();

    const { default: Home } = await import("../app/page");
    const element = await Home();

    const p = (element as React.ReactElement<{ children: React.ReactNode[] }>)
      .props.children as React.ReactElement[];
    const pTag = p.find(
      (c): c is React.ReactElement =>
        typeof c === "object" && c !== null && (c as React.ReactElement).props?.["data-testid"] === "backend-message"
    );
    expect(pTag).toBeDefined();
    expect(pTag!.props.children).toBe("Backend unavailable");
  });

  it("returns 'Backend unavailable' when backend responds with a non-2xx status", async () => {
    global.fetch = makeFetchHttpError(503);

    const { default: Home } = await import("../app/page");
    const element = await Home();

    const p = (element as React.ReactElement<{ children: React.ReactNode[] }>)
      .props.children as React.ReactElement[];
    const pTag = p.find(
      (c): c is React.ReactElement =>
        typeof c === "object" && c !== null && (c as React.ReactElement).props?.["data-testid"] === "backend-message"
    );
    expect(pTag).toBeDefined();
    expect(pTag!.props.children).toBe("Backend unavailable");
  });
});
