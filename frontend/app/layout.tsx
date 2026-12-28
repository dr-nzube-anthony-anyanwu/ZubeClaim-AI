import type { Metadata } from "next";
import "./globals.css";
export const metadata: Metadata = {
  title: "ZubeClaim AI | Secure claims technology",
  description: "Smarter claims. Faster decisions. Better healthcare.",
};
export default function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  return <html lang="en"><body>{children}</body></html>;
}
