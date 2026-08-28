import type { Metadata } from "next";
import { getRuntimeAppConfig } from "../lib/runtime-config";
import "./globals.css";

export const dynamic = "force-dynamic";

export const generateMetadata = (): Metadata => {
  const { name, description } = getRuntimeAppConfig();

  return {
    title: name,
    description,
  };
};

export default function RootLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  const { locale } = getRuntimeAppConfig();

  return (
    <html lang={locale}>
      <body>{children}</body>
    </html>
  );
}
