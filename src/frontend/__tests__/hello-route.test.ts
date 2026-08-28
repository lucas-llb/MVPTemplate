/** @jest-environment node */

describe("runtime hello proxy", () => {
  afterEach(() => {
    jest.restoreAllMocks();
    delete process.env.BACKEND_URL;
  });

  it("reads BACKEND_URL when the request executes and preserves backend response", async () => {
    const upstreamResponse = new Response(JSON.stringify({ message: "Hello from Backend" }), {
      status: 200,
      headers: {
        "content-type": "application/json",
        "x-trace-id": "runtime-trace",
      },
    });
    global.fetch = jest.fn().mockResolvedValue(upstreamResponse);

    const { GET } = await import("../app/api/hello/route");
    process.env.BACKEND_URL = " http://runtime-backend:8080/// ";

    const response = await GET();

    expect(global.fetch).toHaveBeenCalledWith("http://runtime-backend:8080/api/hello", {
      cache: "no-store",
    });
    expect(response.status).toBe(200);
    await expect(response.json()).resolves.toEqual({ message: "Hello from Backend" });
    expect(response.headers.get("x-trace-id")).toBe("runtime-trace");
  });

  it("returns a safe gateway error when backend is unavailable", async () => {
    global.fetch = jest.fn().mockRejectedValue(new Error("private backend details"));

    const { GET } = await import("../app/api/hello/route");

    const response = await GET();

    expect(response.status).toBe(502);
    await expect(response.json()).resolves.toEqual({ message: "Backend unavailable" });
  });
});
