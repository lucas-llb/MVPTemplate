export interface HelloResponse {
  message: string;
}

export type ApiError = {
  message: string;
  traceId?: string;
};

export const DEFAULT_BACKEND_URL = "http://localhost:5000";
export const BACKEND_UNAVAILABLE_MESSAGE = "Backend unavailable";

export const normalizeBackendUrl = (value: string | undefined): string =>
  (value?.trim() || DEFAULT_BACKEND_URL).replace(/\/+$/, "");

export const getBackendUrl = (): string => normalizeBackendUrl(process.env.BACKEND_URL);

const isHelloResponse = (value: unknown): value is HelloResponse =>
  typeof value === "object" &&
  value !== null &&
  "message" in value &&
  typeof value.message === "string";

const fetchHello = async (): Promise<HelloResponse> => {
  const response = await fetch(`${getBackendUrl()}/api/hello`, {
    cache: "no-store",
  });

  if (!response.ok) {
    throw new Error("Backend request failed");
  }

  const payload: unknown = await response.json();
  if (!isHelloResponse(payload)) {
    throw new Error("Invalid backend response");
  }

  return payload;
};

export const getHelloMessage = async (): Promise<string> => {
  try {
    return (await fetchHello()).message;
  } catch {
    return BACKEND_UNAVAILABLE_MESSAGE;
  }
};
