describe("hello API client", () => {
  afterEach(() => {
    jest.restoreAllMocks();
    delete process.env.BACKEND_URL;
  });

  it("normalizes configured backend URL before fetching", async () => {
    process.env.BACKEND_URL = " http://backend:8080/// ";
    global.fetch = jest.fn().mockResolvedValue({
      ok: true,
      json: jest.fn().mockResolvedValue({ message: "Hello" }),
    });

    const { getHelloMessage } = await import("../lib/api");
    await expect(getHelloMessage()).resolves.toBe("Hello");

    expect(global.fetch).toHaveBeenCalledWith("http://backend:8080/api/hello", {
      cache: "no-store",
    });
  });

  it("uses localhost default when backend URL is absent", async () => {
    global.fetch = jest.fn().mockResolvedValue({
      ok: true,
      json: jest.fn().mockResolvedValue({ message: "Hello" }),
    });

    const { getHelloMessage } = await import("../lib/api");
    await getHelloMessage();

    expect(global.fetch).toHaveBeenCalledWith("http://localhost:5000/api/hello", {
      cache: "no-store",
    });
  });

  it("returns safe fallback for malformed successful response", async () => {
    global.fetch = jest.fn().mockResolvedValue({
      ok: true,
      json: jest.fn().mockResolvedValue({ detail: "internal stack trace" }),
    });

    const { getHelloMessage } = await import("../lib/api");
    await expect(getHelloMessage()).resolves.toBe("Backend unavailable");
  });
});
