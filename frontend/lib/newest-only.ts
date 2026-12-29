/**
 * Answers can overtake each other. When a list is asked for again, an older answer that arrives late is ignored;
 * otherwise the page would go back to showing what is no longer true.
 */
export function newestOnly() {
  let newest = 0;
  return <T>(answer: Promise<T>, onAnswer: (value: T) => void, onProblem: (error: unknown) => void): void => {
    const mine = ++newest;
    answer.then((value) => { if (mine === newest) onAnswer(value); }, (error: unknown) => { if (mine === newest) onProblem(error); });
  };
}
