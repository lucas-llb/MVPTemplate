describe("Next.js frontend configuration", () => {
  afterEach(() => {
    jest.resetModules();
    delete process.env.BACKEND_URL;
  });

  it("does not resolve backend URL in next.config during the build", async () => {
    const { default: nextConfig } = await import("../next.config");

    expect(nextConfig.rewrites).toBeUndefined();
  });

  it("provides required security headers for every route", async () => {
    const { default: nextConfig } = await import("../next.config");
    const headers = await nextConfig.headers!();

    expect(headers).toEqual([
      expect.objectContaining({
        source: "/:path*",
        headers: expect.arrayContaining([
          { key: "X-Content-Type-Options", value: "nosniff" },
          { key: "Referrer-Policy", value: "strict-origin-when-cross-origin" },
          { key: "X-Frame-Options", value: "DENY" },
          { key: "Permissions-Policy", value: "geolocation=(), microphone=(), camera=()" },
        ]),
      }),
    ]);
  });
});
