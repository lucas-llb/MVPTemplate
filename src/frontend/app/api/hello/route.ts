import {
  BACKEND_UNAVAILABLE_MESSAGE,
  getBackendUrl,
} from "../../../lib/api";

export const dynamic = "force-dynamic";
export const runtime = "nodejs";

export async function GET(): Promise<Response> {
  try {
    const response = await fetch(`${getBackendUrl()}/api/hello`, {
      cache: "no-store",
    });

    return new Response(response.body, {
      status: response.status,
      statusText: response.statusText,
      headers: response.headers,
    });
  } catch {
    return Response.json(
      { message: BACKEND_UNAVAILABLE_MESSAGE },
      { status: 502 },
    );
  }
}
