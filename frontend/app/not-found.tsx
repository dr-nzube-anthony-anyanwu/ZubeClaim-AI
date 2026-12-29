import Link from "next/link";
import { connection } from "next/server";
import { PageIntro, SiteFrame } from "../components/site/site-frame";

export default async function NotFound() {
  await connection(); // the security nonce needs a page made for this request
  return (
    <SiteFrame>
      <PageIntro eyebrow="Error 404" title="Page not found.">The address may be mistyped, or the page has moved.</PageIntro>
      <div className="wide block"><Link href="/" className="button large">Return to the home page</Link></div>
    </SiteFrame>
  );
}
