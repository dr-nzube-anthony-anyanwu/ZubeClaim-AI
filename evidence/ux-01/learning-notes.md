# UX-01 learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and something to try.

## 1. A design system instead of many pretty pages
- **Idea:** colours, spacing, buttons and labels are written down once. Every page uses the same parts.
- **CSS:** `--teal: #087f79` is a *variable*. Change it in one place and every page follows.
- **In a company:** designers and developers share such a system, so ten people can build pages that look like one product.
- **Try it:** change `--teal` in `frontend/app/globals.css`, look at the website, and change it back.

## 2. A page must not promise what the software cannot do
- **Threat:** a "Create account" form says "Thank you" and sends nothing. People trust it and wait.
- **Control:** the page explains how invitations work and has no form. What is not built says "Planned".
- **Test:** `the home page promises nothing that is not there` fails if a form appears there.

## 3. Beautiful and strict at the same time
- **Threat:** an attacker slips their own style or script into a page.
- **Control:** our security policy refuses styles and scripts inside the page. The 3D cards therefore use CSS classes from our own file, and the font comes from our own server.
- **Test:** `every public link leads somewhere, and pictures and fonts come from us` watches every request the browser makes.

## 4. Ask before something final
- **Threat:** a click on the wrong button records a decision that can never be edited.
- **Control:** a question names what will happen. "Go back" is chosen first, and Escape means no.
- **React:** `await confirmFirst(...)` waits for a person like it waits for a server. This is called a *promise*.
- **Test:** `a final step can be left without anything happening`.

## 5. Colour is not enough
- **Threat:** a colour-blind reviewer cannot tell a green label from a red one.
- **Control:** every label has words, and the contrast is measured, not guessed. Our teal passes on white with 4.86 to 1; the rule asks for 4.5.
- **Try it:** open the home page, put the mouse away, and use Tab, Enter and the arrow keys.

## 6. A list of all doors
- **Threat:** somebody adds a new address and forgets who may use it.
- **Control:** `access-rules.txt` lists all 89 addresses with their rule. A new one fails the test until its rule is written down.
- **C#:** the test asks the running program for its *endpoints* instead of reading the code, so nothing can hide.
- **Test:** `Every_address_has_the_access_rule_that_was_written_down`.
