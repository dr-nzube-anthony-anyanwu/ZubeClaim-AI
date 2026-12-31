/** Our own small line icons. They only decorate: the words beside them carry the meaning. */
const shapes = {
  home: "M4 11 12 4l8 7M6 9.5V20h12V9.5M10 20v-6h4v6",
  coverage: "M12 3 5 6v5c0 4.5 3 8.300 7 10 4-1.700 7-5.5 7-10V6l-7-3ZM9 12l2 2 4-4",
  claims: "M7 3h7l4 4v14H7a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1ZM14 3v4h4M9 12h6M9 16h6",
  payments: "M3 7h18v11H3zM3 11h18M7 15h3",
  questions: "M4 5h16v11H9l-5 4zM9.5 9a2.5 2.5 0 1 1 3.5 2.300c-.7.3-1 .7-1 1.200M12 14v.01",
  activity: "M12 7v5l3 2M4 12a8 8 0 1 0 2.5-5.800M4 4v4h4",
  platform: "M4 20V6l8-3 8 3v14M4 20h16M8 9h2M14 9h2M8 13h2M14 13h2M10 20v-3h4v3",
  account: "M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8ZM4 20c1-3.5 4-5 8-5s7 1.5 8 5",
  eye: "M2.5 12S6 5.5 12 5.5 21.5 12 21.5 12 18 18.5 12 18.5 2.5 12 2.5 12ZM12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6Z",
  glasses: "M6.5 17a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7ZM17.5 17a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7ZM10 13c1.300-1 2.700-1 4 0M3 13l2-6h2M21 13l-2-6h-2",
  lens: "M4 14c0-4 5-8 10-8 4 0 6 2 6 4 0 4-5 8-10 8-4 0-6-2-6-4ZM7.5 13.5c.5-2 3-4 5.5-4.300",
  medicine: "M9 3h6v4H9zM7.5 7h9l1 3v10a1 1 0 0 1-1 1h-9a1 1 0 0 1-1-1V10zM12 12v5M9.5 14.5h5",
  scan: "M4 8V5a1 1 0 0 1 1-1h3M16 4h3a1 1 0 0 1 1 1v3M20 16v3a1 1 0 0 1-1 1h-3M8 20H5a1 1 0 0 1-1-1v-3M8 12h8",
  approval: "M6 5h12v16H6zM9 3h6v4H9zM9 14l2 2 4-4",
  list: "M4 6h.01M4 12h.01M4 18h.01M8 6h12M8 12h12M8 18h12",
  check: "m5 12.5 4.5 4.5L19 7.5",
  cross: "m6 6 12 12M18 6 6 18",
  arrow: "M5 12h14M13 6l6 6-6 6",
  chevron: "m7 10 5 5 5-5",
  menu: "M4 7h16M4 12h16M4 17h16",
  lock: "M6 11h12v9H6zM8.5 11V8a3.5 3.5 0 0 1 7 0v3",
  people: "M9 11a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7ZM2.5 20c.7-3.5 3-5 6.5-5s5.800 1.5 6.5 5M16 4.5a3.5 3.5 0 0 1 0 6.5M18 15.5c2 .7 3.200 2.200 3.5 4.5",
  phone: "M6 3h3l2 5-2.5 1.5a11 11 0 0 0 6 6L16 13l5 2v3a3 3 0 0 1-3 3C10 21 3 14 3 6a3 3 0 0 1 3-3Z",
  spark: "M12 3l1.800 5.200L19 10l-5.200 1.800L12 17l-1.800-5.200L5 10l5.200-1.800zM19 16v4M17 18h4",
  signout: "M10 4H5v16h5M14 8l4 4-4 4M18 12H9",
  clock: "M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18ZM12 7v5l3 2",
  warning: "M12 4 2.5 20h19zM12 10v4M12 17v.01",
  mail: "M3 6h18v12H3zM3 7l9 6 9-6",
} as const;

export type IconName = keyof typeof shapes;

export function Icon({ name, className }: { name: IconName; className?: string }) {
  return <svg className={className ? `icon ${className}` : "icon"} viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d={shapes[name]} /></svg>;
}
