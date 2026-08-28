import { isValidElement, type ReactElement, type ReactNode } from "react";

type MessageProps = {
  children?: ReactNode;
  "data-testid"?: string;
};

type MessageElement = ReactElement<MessageProps>;

const findMessage = (node: ReactNode): MessageElement | undefined => {
  if (Array.isArray(node)) {
    return node.map(findMessage).find((child) => child !== undefined);
  }
  if (!isValidElement(node)) {
    return undefined;
  }
  const elementNode = node as MessageElement;
  if (elementNode.props["data-testid"] === "backend-message") {
    return elementNode;
  }
  return findMessage(elementNode.props.children);
};

const messageFromPage = (element: ReactElement): string => {
  const message = findMessage(element);
  if (!message) {
    throw new Error("backend message element not found");
  }
  return message.props.children as string;
};

describe("Home page", () => {
  afterEach(() => {
    jest.restoreAllMocks();
  });

  it("renders exact backend message in the stable test target", async () => {
    global.fetch = jest.fn().mockResolvedValue({
      ok: true,
      json: jest.fn().mockResolvedValue({ message: "Hello from Backend" }),
    });

    const { default: Home } = await import("../app/page");
    const element = await Home();

    expect(messageFromPage(element)).toBe("Hello from Backend");
  });

  it("renders safe unavailable state when backend fails", async () => {
    global.fetch = jest.fn().mockRejectedValue(new Error("secret stack trace"));

    const { default: Home } = await import("../app/page");
    const element = await Home();

    expect(messageFromPage(element)).toBe("Backend unavailable");
  });
});
