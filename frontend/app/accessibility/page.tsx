import type { Metadata } from "next";
import { connection } from "next/server";
import { PageIntro, SiteFrame } from "../../components/site/site-frame";

export const metadata: Metadata = { title: "Accessibility" };

export default async function AccessibilityPage() {
  await connection();
  return (
    <SiteFrame>
      <PageIntro eyebrow="Accessibility" title="Built to be used by everyone">An eye care product should work for people who see little or nothing.</PageIntro>
      <div className="wide prose">
        <h2>What we do</h2>
        <ul><li>Every page works with the keyboard alone.</li><li>Pages have headings, labels and landmarks for screen readers.</li><li>Text and buttons have enough contrast, and colour never carries a meaning alone.</li><li>Pages fit phones, tablets and computers, and movement stops if your device asks for less of it.</li></ul>
        <h2>What we check</h2>
        <p>Every main page is checked automatically against WCAG 2.2, levels A and AA, in Chromium on a small and a large screen.</p>
        <h2>What we have not done</h2>
        <p>Automatic checks find many problems, not all. Nobody who uses a screen reader every day has tested these pages yet, and Safari and Firefox are not checked automatically.</p>
      </div>
    </SiteFrame>
  );
}
