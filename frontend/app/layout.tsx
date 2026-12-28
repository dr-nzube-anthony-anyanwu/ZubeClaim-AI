import type { Metadata } from "next";
import "./globals.css";
export const metadata: Metadata = {
  title: "ZubeClaim AI | Secure claims technology",
  description: "Smarter claims. Faster decisions. Better healthcare.",
};
export default function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  // Browser extensions such as ColorZilla add attributes to <body>. This silences the warning for that one
  // element only; differences inside the page are still reported.
  return <html lang="en"><body suppressHydrationWarning>{children}</body></html>;
}
