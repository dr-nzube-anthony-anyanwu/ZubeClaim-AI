import type { Metadata } from "next";
import localFont from "next/font/local";
import "./globals.css";
import "./site.css";
import "./workspace.css";

// Plus Jakarta Sans, SIL Open Font License (fonts/OFL.txt). Served by us; nothing is loaded from elsewhere.
const jakarta = localFont({ src: "./fonts/plus-jakarta-sans.woff2", weight: "200 800", variable: "--jakarta", display: "swap" });

export const metadata: Metadata = {
  title: { default: "ZubeClaim AI | Eye care insurance and claims", template: "%s | ZubeClaim AI" },
  description: "Clearer coverage. Smarter claims. Better vision. One secure workflow for eye clinics, HMOs and insured members.",
};
export default function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  // Browser extensions such as ColorZilla add attributes to <body>. This silences the warning for that one
  // element only; differences inside the page are still reported.
  return <html lang="en" className={jakarta.variable}><body suppressHydrationWarning>{children}</body></html>;
}
