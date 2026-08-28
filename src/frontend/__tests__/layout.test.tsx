import type { ReactElement } from "react";

describe("root layout environment contract", () => {
  afterEach(() => {
    jest.resetModules();
    delete process.env.APP_NAME;
    delete process.env.APP_DESCRIPTION;
    delete process.env.APP_LOCALE;
  });

  it("uses configured app metadata and locale", async () => {
    process.env.APP_NAME = "Example App";
    process.env.APP_DESCRIPTION = "Example description";
    process.env.APP_LOCALE = "pt-BR";

    const { default: RootLayout, generateMetadata } = await import("../app/layout");
    const element = RootLayout({ children: "content" }) as ReactElement<{ lang?: string }>;

    expect(generateMetadata()).toEqual({
      title: "Example App",
      description: "Example description",
    });
    expect(element.props.lang).toBe("pt-BR");
  });

  it("reads APP_* values again on later runtime renders", async () => {
    const { default: RootLayout, generateMetadata } = await import("../app/layout");

    process.env.APP_NAME = "Runtime App";
    process.env.APP_DESCRIPTION = "Runtime description";
    process.env.APP_LOCALE = "es";

    const firstElement = RootLayout({ children: "content" }) as ReactElement<{ lang?: string }>;
    expect(generateMetadata()).toEqual({
      title: "Runtime App",
      description: "Runtime description",
    });
    expect(firstElement.props.lang).toBe("es");

    process.env.APP_NAME = "Promoted App";
    process.env.APP_DESCRIPTION = "Promoted description";
    process.env.APP_LOCALE = "pt-BR";

    const secondElement = RootLayout({ children: "content" }) as ReactElement<{ lang?: string }>;
    expect(generateMetadata()).toEqual({
      title: "Promoted App",
      description: "Promoted description",
    });
    expect(secondElement.props.lang).toBe("pt-BR");
  });

  it("defaults locale to en when environment is absent", async () => {
    const { default: RootLayout } = await import("../app/layout");
    const element = RootLayout({ children: "content" }) as ReactElement<{ lang?: string }>;

    expect(element.props.lang).toBe("en");
  });
});
