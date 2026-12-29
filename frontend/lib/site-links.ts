/** The public pages. The header, the footer and the tests read the same list. */
export const solutions = [
  { href: "/solutions/clinics", label: "For eye clinics" },
  { href: "/solutions/insurers", label: "For HMOs and insurers" },
  { href: "/solutions/members", label: "For insured members" },
];
export const footer = [
  { title: "Product", links: [{ href: "/#product", label: "Product tour" }, { href: "/#coverage", label: "Eye care benefits" }, { href: "/#how-it-works", label: "How it works" }, { href: "/#ai", label: "AI assistance" }] },
  { title: "Solutions", links: solutions },
  { title: "Company", links: [{ href: "/#about", label: "About" }, { href: "/#questions", label: "Common questions" }] },
  { title: "Trust", links: [{ href: "/security", label: "Security" }, { href: "/privacy", label: "Privacy" }, { href: "/terms", label: "Terms" }, { href: "/accessibility", label: "Accessibility" }] },
];
