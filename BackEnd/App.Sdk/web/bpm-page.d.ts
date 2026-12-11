// The contract between a process page and its page.js (SDK 1.2, README decision 7). Like the C# SDK it only grows:
// a product update adds members, never removes or changes one (the C# side is guarded by PublicApiAnalyzers; this
// file is guarded by review). A page folder:
//   App.Processes/<Process>/Pages/<Name>/page.html   the layout (plain HTML; fields: <bpm-field name="Code">)
//                                         page.css    this page's style (rules start with .bpm-page-root)
//                                         page.js     this file's default export, below
//                                         page.config.json  which process / step (GUIDs)
//
//   export default function (page) { … }
//
// Rules (so product updates never break it - the contract only grows):
//   - The function runs every time the page is drawn (first load, and after the backend redraws it
//     when a value changes): write it so running it again does the same thing.
//   - It is for how the page looks and for fetching data through the process's named queries
//     ([Command("name")] in its C# code). Validation, hiding data and the next step are the C# code's
//     (a field hidden on the step never reaches the page at all).
//   - A failure in it is logged and ignored: the page and the form still work.

export interface BpmPageField {
  /** The field's code (its C# property name). */
  readonly name: string;
  readonly element: HTMLElement;
  /** Read: what will be sent. Write: puts a value in (the backend checks it when sent). */
  value: unknown;
}

export interface BpmPageSection {
  readonly element: HTMLElement;
  /** Show or hide the section on the screen (only the view; its fields are still sent). */
  show(visible: boolean): void;
  /**
   * Its title folds and unfolds it. (SDK 1.17: data-collapsible="closed" on the section in page.html starts it folded,
   * and what the person opened stays open when the page is drawn again - no page.js needed.)
   */
  collapsible(on: boolean): void;
  collapse(folded: boolean): void;
}

export interface BpmPage {
  /** The page's own box (.bpm-page-root); page.css rules start with it. */
  readonly root: HTMLElement;
  /**
   * SDK 1.17: whether the viewer can act on this step now - the person it waits for (TaskDto.CanAct, and not held by
   * its sub-processes). False for someone who only reads the process (its initiator, a manager, a watcher): the page is
   * read-only for them, e.g. show "Your step: …" only when true. Always true on a start form (its viewer may start it).
   */
  readonly canAct: boolean;
  /** A field by its code; null when this step does not show it. */
  field(name: string): BpmPageField | null;
  /** A section by its id attribute. */
  section(id: string): BpmPageSection | null;
  /**
   * Runs the process's [Command("name")] with these arguments and the values typed so far; resolves
   * with what it returned. It may read and write; CommandResult.Fail rejects with its message.
   */
  command<T = unknown>(name: string, args?: Record<string, unknown>): Promise<T>;
  /** "change": a value on the page changed. */
  on(event: "change", listener: () => void): void;
  /** Fills the page's <bpm-list> and <bpm-tree> again (SDK 1.14), e.g. after a command saved something they show. */
  refreshLists(): void;
}
