import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { connection } from "next/server";
import { Icon } from "../../../components/icons";
import { Pill } from "../../../components/pill";
import { PageIntro, SiteFrame } from "../../../components/site/site-frame";

interface Solution { eyebrow: string; title: string; intro: string; parts: [string, string][]; planned: string[] }
const pages: Record<string, Solution> = {
  clinics: {
    eyebrow: "For eye clinics and hospitals", title: "Know the answer before the examination",
    intro: "Check a patient's cover, send a complete claim and see at once what needs your attention.",
    parts: [["Check cover", "Enter member number, birth date, service and date. You see the answer, the reason and what the patient pays."],
      ["Build the claim", "Start from the check, add the services and attach documents. Files are scanned for viruses first."],
      ["Answer questions", "A question from the insurer comes back to the same claim. Your answer becomes a new version."],
      ["Accept or appeal", "Accept a partly approved amount, or ask for a second look by a different reviewer."]],
    planned: ["Checking all eye care benefits of a patient at once", "Requesting prior authorization on screen"],
  },
  insurers: {
    eyebrow: "For HMOs and insurers", title: "Clear plans, explained decisions",
    intro: "From publishing a plan to paying a claim, each step has one responsible person and a full history.",
    parts: [["Plans and prices", "Publish dated versions with prices, patient shares and waiting periods. Published versions are final."],
      ["Review with evidence", "Services, plan rules and documents side by side, with hints about things worth a closer look."],
      ["Second approval", "Large amounts need two reviewers. You set the amount."],
      ["Payment by two officers", "One prepares, another authorizes. The ledger must balance. All payments are simulated."],
      ["Audit", "Auditors read claims, payments and activity without being able to change anything."]],
    planned: ["Limits per eye care benefit and fixed co-payments", "Deciding prior authorization requests"],
  },
  members: {
    eyebrow: "For insured members", title: "Your cover and your claims, in plain words",
    intro: "See what your plan covers, where a claim is, and what you can do when you disagree.",
    parts: [["Your plan", "The services your plan covers, your share, waiting periods and how much of the yearly limit is used."],
      ["Your claims", "Each claim with its status, decision and reason."],
      ["A second look", "Appeal a refused or partly approved claim. Someone new will decide."],
      ["Your privacy", "Only you see your pages. Two-step sign-in is always required."]],
    planned: ["What remains of each eye care benefit"],
  },
};

type Props = { params: Promise<{ who: string }> };
const find = async (params: Props["params"]) => { const { who } = await params; return Object.hasOwn(pages, who) ? pages[who] : null; };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  return { title: (await find(params))?.eyebrow ?? "Page not found" };
}

export default async function SolutionPage({ params }: Props) {
  await connection();
  const page = await find(params);
  if (!page) notFound();
  return (
    <SiteFrame>
      <PageIntro eyebrow={page.eyebrow} title={page.title}>{page.intro}</PageIntro>
      <section className="block" aria-labelledby="today"><div className="wide">
        <h2 id="today">What you can do today</h2>
        <ul className="part-cards">{page.parts.map(([title, text]) => <li key={title}><Icon name="check" /><h3>{title}</h3><p>{text}</p></li>)}</ul>
        <h2>Planned next</h2>
        <ul className="planned-list">{page.planned.map((text) => <li key={text}><Pill tone="planned">Planned</Pill> {text}</li>)}</ul>
        <div className="actions"><Link href="/create-account" className="button large">Create account</Link><Link href="/sign-in" className="button bordered large">Sign in</Link></div>
      </div></section>
    </SiteFrame>
  );
}
