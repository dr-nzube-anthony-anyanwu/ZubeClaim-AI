import { expect, type Browser, type BrowserContext, type Page } from "@playwright/test";
import { createHmac, randomUUID } from "node:crypto";
import { execFileSync } from "node:child_process";
import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";

const password = "a long fictional phrase";

/** The newest letter for one address. The API of this test run writes them to its own folder. */
export function invitationFor(email: string): string {
  const folder = process.env.ZUBECLAIM_TEST_OUTBOX!;
  const letter = readdirSync(folder).sort().reverse().map((file) => readFileSync(join(folder, file), "utf8")).find((text) => text.includes(`To: ${email}\n`));
  if (!letter) throw new Error("no invitation was written");
  return /#(\S+)/.exec(letter)![1];
}

export const newEmail = (name: string) => `${name}-${randomUUID().slice(0, 8)}@people.example`;

/** Nobody can wait an hour in a test. The history of one request moves into the past, in the test database only. */
export const passTime = (path: string, minutes: number): void => {
  execFileSync("dotnet", [process.env.ZUBECLAIM_TEST_TOOL!, "pass-time", path.split("/").at(-1)!, String(minutes)], { stdio: "pipe" });
};

/** What an authenticator app calculates (RFC 6238). */
function code(secret: string): string {
  const bits = [...secret].map((c) => "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".indexOf(c).toString(2).padStart(5, "0")).join("");
  const key = Buffer.from(bits.match(/.{8}/g)!.map((byte) => parseInt(byte, 2)));
  const step = Buffer.alloc(8);
  step.writeBigInt64BE(BigInt(Math.floor(Date.now() / 30_000)));
  const hash = createHmac("sha1", key).update(step).digest();
  return String((hash.readUInt32BE(hash[19] & 15) & 0x7fffffff) % 1_000_000).padStart(6, "0");
}

export class Person {
  readonly problems: string[] = [];
  private constructor(readonly context: BrowserContext, readonly page: Page) {
    page.on("pageerror", (error) => this.problems.push(error.message));
    page.on("console", (message) => {
      // The browser reports every refused request; the tests check refusals themselves.
      if (message.type() === "error" && !message.text().startsWith("Failed to load resource")) this.problems.push(message.text());
    });
  }

  /** Somebody who has not signed in. */
  static async visit(browser: Browser): Promise<Person> {
    const context = await browser.newContext();
    return new Person(context, await context.newPage());
  }

  /** Opens an invitation in a fresh browser window, creates the account and, if asked, turns on two-step sign-in. */
  static async join(browser: Browser, email: string, name: string, twoSteps = true): Promise<Person> {
    const context = await browser.newContext();
    const person = new Person(context, await context.newPage());
    const { page } = person;
    await page.goto(`/invitation#${invitationFor(email)}`);
    await page.getByLabel("Your name").fill(name);
    await page.getByLabel("Choose a password").fill(password);
    await page.getByRole("button", { name: "Accept invitation" }).click();
    if (twoSteps) {
      await page.getByLabel("Your password").fill(password);
      await page.getByRole("button", { name: "Start" }).click();
      const secret = (await page.locator(".secret").innerText()).replaceAll(" ", "");
      await page.getByLabel("6-digit code from the app").fill(code(secret));
      await page.getByRole("button", { name: "Turn on" }).click();
      await page.getByRole("button", { name: "I have saved them" }).click();
    }
    await expect(page.getByRole("navigation", { name: "Main" })).toBeVisible();
    return person;
  }

  /** The same requests the pages make, for setup that is not the subject of a test. */
  async send(path: string, data: object, method = "POST"): Promise<{ id: string }> {
    const { token } = await (await this.context.request.get("/api/v1/auth/csrf")).json();
    const response = await this.context.request.fetch(`/api/v1${path}`, { method, data, headers: { "X-CSRF-TOKEN": token } });
    expect(response.ok(), `${path}: ${response.status()}`).toBe(true);
    const text = await response.text();
    return text ? JSON.parse(text) : { id: "" };
  }

  async status(path: string): Promise<number> {
    return (await this.context.request.get(`/api/v1${path}`)).status();
  }

  async press(name: string): Promise<void> {
    await this.page.getByRole("button", { name, exact: true }).first().click();
  }

  /** Final steps ask first. The question must name what will happen, and only the clear yes carries it out. */
  async pressAndAgree(name: string, question: string | RegExp, yes: string): Promise<void> {
    await this.press(name);
    const box = this.page.getByRole("alertdialog", { name: "Are you sure?" });
    await expect(box).toContainText(question);
    // The box closes before the server has answered. Going on too early shows other people the old state.
    const answered = this.page.waitForResponse((response) => response.request().method() !== "GET");
    await box.getByRole("button", { name: yes, exact: true }).click();
    await expect(box).toBeHidden();
    await answered;
  }

  async sees(text: string | RegExp): Promise<void> {
    await expect(this.page.getByText(text).first()).toBeVisible();
  }
}
