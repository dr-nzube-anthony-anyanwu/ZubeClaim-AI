# 08 Mobile design system

## Same family, native manners
The brand stays as approved: the eye mark, "ZubeClaim AI", and "Clearer coverage. Smarter claims. Better vision." The app uses Android's own ways for back, dates, sharing and questions.

## Colours
Taken from `frontend/app/globals.css`. A test compares both lists.

| Name | Light | Use |
|---|---|---|
| Midnight | #101B31 | Text, top of the app |
| Teal | #087F79, pressed #066661 | Main action, one for each screen |
| Violet | #6950D8, deep #5238C4 | Computer help, focus, highlights |
| Cloud | #F4F8FB | Background |
| Slate | #475569 | Smaller text |
| Line | #D9E3EA | Borders |
| Good, warning, danger, info | #146C3C, #854500, #B42318, #1C5A99 | States, always with a word |

**Dark theme:** the website has none, so it is an addition and comes in M15. Until then the app stays light, also when the phone is dark. Every dark pair must reach the same contrast as the light one.

## Type
Plus Jakarta Sans, as on the website (free licence, already in the project). The app needs it as a font file for apps; M01 takes it from the official source and checks the licence. Body text 16, titles 22 to 28. All text follows the size that the person set on the phone.

## Parts
| Part | Rule |
|---|---|
| Card | One subject, one tap target, state at the top right |
| Pill | State in words, with a dot |
| Amount | Always "NGN 36,000.00", right-aligned in lists, never cut off. Too long: a new line |
| Bar for what is left | Always with both numbers in words |
| Chart | Only for sums by age. Words and numbers beside it; the same content as a list for screen readers |
| Form | Label above the field, help below, one column, never filled in with an expected amount, nothing chosen beforehand |
| Final step | Question with a clear verb: "Yes, record it". Never "OK" |
| Loading | Grey shapes, after 0.3 seconds, so that quick answers do not flicker |
| Empty | One sentence that says what would be here and how it starts |
| Problem | What happened, what to do, and the typed text stays |
| Success | Only after the server has confirmed |
| Computer help | Violet edge, "can be wrong, you decide", sources one tap away |

## Words
The same words as on the website, from the same list of cases. Plain English, short sentences. An outside answer is "recorded by your clinic". An estimate is no promise. Money is pretend money.

## Accessibility
| Rule | Check |
|---|---|
| Every control has a spoken name; pictures without meaning are silent | TalkBack, by hand, at every step |
| At least 48 by 48 units for a finger | Automatic check |
| Contrast 4.5 to 1 for text, 3 to 1 for shapes | Calculated from the colour list |
| Text at 200% without loss | Pictures at 100% and 200% |
| Colour is never alone | Review |
| News is spoken: saved, refused, loading finished | TalkBack |
| Less movement, if the phone asks for it | By hand |
| Order of reading equals order of looking | TalkBack |

People with weak eyesight are our users more often than elsewhere. Large text is therefore the first test, not the last.

## Pictures and demonstrations
The eye mark and the generated clinic photo may be reused. New pictures need the owner's yes. Every picture for a report shows made-up data only.
