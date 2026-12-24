// The screens' texts in Turkish: the same parts as en.ts, each with every key of its English part (the compiler says when one is
// missing or extra). A new language is a folder like tr/ with its parts and a file like this one.
import type en from "./en.js";
import core from "./tr/core.js";
import design from "./tr/design.js";
import run from "./tr/run.js";
import work from "./tr/work.js";

const tr: Record<keyof typeof en, string> = { ...core, ...run, ...design, ...work };

export default tr;
