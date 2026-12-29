"use client";

import { useState } from "react";
import { Only } from "../../components/app-frame";
import { Field, Form } from "../../components/form";
import { send, type Answer } from "../../lib/api-client";
import { answerText, metricText, periodText } from "../../lib/assistant-text";

export function Questions() {
  return <Only roles={["InsurerAdmin", "ProviderAdmin", "Auditor"]}>{(me) => <Ask key={me.organization?.id} isInsurer={me.organization?.type === "Insurer"} />}</Only>;
}

function Ask({ isInsurer }: { isInsurer: boolean }) {
  const [answer, setAnswer] = useState<Answer | null>(null);
  const shown = answer?.understood ? answerText(answer) : null;
  return (
    <>
      <div className="panel">
        <h2>Ask</h2>
        <Form button="Ask" onSend={async ({ text }) => { setAnswer(null); setAnswer(await send<Answer>("POST", "/questions", { text })); }}>
          <Field label="Your question" name="text" minLength={3} maxLength={200} autoComplete="off" hint="For example: How many claims were refused last month? Only totals of your own organization. Leave out names and numbers of people." />
        </Form>
        <div role="status">
          {shown && <div className="answer yes"><h3>{shown.value}</h3><p>{shown.title}</p>
            {answer?.understoodByModel && <p>A language model chose this from our list. The number comes from our own records. Please check that it is what you meant.</p>}</div>}
          {answer && !answer.understood && <div className="answer no"><h3>I am not sure what you mean</h3><p>Please choose from the list below. I do not guess.</p></div>}
        </div>
      </div>
      <div className="panel">
        <h2>Choose from the list</h2>
        <Form button="Show" onSend={async ({ metric, period }) => { setAnswer(null); setAnswer(await send<Answer>("POST", "/questions/measure", { metric, period })); }}>
          <label className="field"><span>What</span>
            <select name="metric">{Object.entries(metricText).filter(([key]) => isInsurer || key !== "PaymentsWithoutAnswer").map(([key, text]) => <option key={key} value={key}>{text}</option>)}</select></label>
          <label className="field"><span>When</span>
            <select name="period" defaultValue="ThisMonth">{Object.entries(periodText).map(([key, text]) => <option key={key} value={key}>{text}</option>)}</select></label>
        </Form>
      </div>
    </>
  );
}
