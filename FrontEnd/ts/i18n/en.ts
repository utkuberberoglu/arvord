// The screens' texts in English (2026-12-06, owner: every language its own file, English too): the shared ones (core) and one
// part per area - running processes and the administration (run), designing processes (design), work tracking, chat and meetings
// (work). A key is "<screen>.<name>" and lives in one part only. i18n.ts reads the keys (TextKey) from here.
import core from "./en/core.js";
import design from "./en/design.js";
import run from "./en/run.js";
import work from "./en/work.js";

const en = { ...core, ...run, ...design, ...work };

export default en;
