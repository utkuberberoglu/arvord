// <bpm-meeting-room> - a meeting's room (user decisions 2026-10-15 and 2026-10-27; Sally). Before going in: the camera's
// picture, the camera and microphone to use, whether each is on; a locked meeting is asked to join (the person knocks).
// Inside: a shared screen - or the one speaking - large, up to eight others small, the rest on pages; on each person a
// raised hand, their connection and the reactions they send. Mute, Camera, Share screen, Raise hand, React, Devices
// (switched while in it), People and Chat (a panel beside the stage), Lock (a host), Leave. The People panel lists who is
// in it - the raised hands first, in the order they went up - and, to a host, who is at the door (Let in / Turn away),
// Mute everyone, and on each person Mute / Lower hand / Remove. The Chat panel is the screen's (chatPane: the screen
// fills it). The only file that loads the media library (livekit-client, kept in vendor/livekit-client; meeting.html maps
// it, nothing else in the product sees it). It only shows and announces: "join" (the person asked to go in), "left"
// { reason }, "host" { action, userId } (a host's choice: the screen asks the backend), "chat" (the Chat panel opened).
// Who is in it comes from the media server; who runs it, its lock and its door are the backend's (manage). A picture is
// attached only while it is shown (the server then sends only those - adaptive stream).
import { ConnectionQuality, DisconnectReason, Room, RoomEvent, Track, createLocalVideoTrack } from "livekit-client";
import type { LocalVideoTrack, Participant } from "livekit-client";
import type { PersonOptionDto } from "../api/types.js";
import { avatar, showMenu, textElement } from "../dom.js";
import { t, type TextKey } from "../i18n.js";
import { offeredReactions } from "./message-list.js";

// The small ones on one page at most (fewer when they do not fit: perPage).
const PER_PAGE = 8;
// A raised hand, as the person's attribute on the media server (the backend's MediaAttributes.Hand): when it went up
// (milliseconds), empty when it is down.
const HAND = "hand";
// A reaction goes to the others on this data topic; it is not kept.
const REACTION = "reaction";
// How long a reaction floats over its sender.
const REACTION_MS = 3000;
const QUALITY: Record<string, TextKey> = {
  [ConnectionQuality.Excellent]: "meetingRoom.goodConnection",
  [ConnectionQuality.Good]: "meetingRoom.goodConnection",
  [ConnectionQuality.Poor]: "meetingRoom.weakConnection",
  [ConnectionQuality.Lost]: "meetingRoom.connectionLost",
};

export interface MeetingLeft {
  reason: string;
}

/** A host's choice (the screen asks the backend); userId: whom it is about. */
export interface MeetingHostAction {
  action: "mute" | "mute-all" | "lower-hand" | "remove" | "lock" | "unlock" | "let-in" | "turn-away";
  userId?: string;
}

/** What the backend says about running the meeting (MeetingDto). */
export interface MeetingManage {
  isHost: boolean;
  isLocked: boolean;
  /** The people in it now who run it (by Id). */
  hosts: readonly string[];
  /** Who is knocking (shown to a host). */
  knocking: readonly PersonOptionDto[];
}

// The camera before going in: starting, on, off (chosen), failed (it would not start), none (no camera), blocked (not allowed).
type CameraState = "starting" | "on" | "off" | "failed" | "none" | "blocked";

// A person's (or a shared screen's) place on the stage, kept while it is shown.
interface Tile {
  figure: HTMLElement;
  video: HTMLVideoElement;
  face: HTMLElement;
  caption: HTMLElement;
  signs: HTMLElement;
  attached: Track | null;
}

export class MeetingRoom extends HTMLElement {
  #room: Room | null = null;
  #preview: LocalVideoTrack | null = null;
  #cameraOn = true;
  #micOn = true;
  #leaving = false;
  #page = 0;
  #large: string | null = null; // who was large: stays large until someone else speaks
  #drawing = 0;
  #manage: MeetingManage = { isHost: false, isLocked: false, hosts: [], knocking: [] };
  #side: "people" | "chat" | null = null;
  #chatUnread = 0;
  readonly #tiles = new Map<string, Tile>();
  readonly #prejoin = part("section", "meeting-prejoin");
  readonly #previewVideo = document.createElement("video");
  readonly #previewOff = textElement("p", "", "meeting-preview-off");
  readonly #cameras = document.createElement("select");
  readonly #mics = document.createElement("select");
  readonly #cameraToggle = control(t("meetingRoom.stopCamera"));
  readonly #micToggle = control(t("meetingRoom.mute"));
  // Before going in, the camera as it really is - what the picture says is what going in does.
  #cameraState: CameraState = "starting";
  #blocked = false; // the browser did not allow the camera and microphone
  #knocking = false;
  #joining = false;
  readonly #resize = new ResizeObserver(() => this.drawSoon());
  readonly #join = textElement("button", t("messageList.join"), "btn-primary");
  readonly #note = textElement("p", "", "meeting-note");
  readonly #body = part("div", "meeting-body");
  readonly #stage = part("section", "meeting-stage");
  readonly #main = part("div", "meeting-main");
  readonly #strip = part("div", "meeting-strip");
  readonly #pager = part("div", "meeting-pages");
  readonly #panel = part("aside", "meeting-side");
  readonly #chatTab = textElement("button", t("menu.chat"), "meeting-side-tab");
  readonly #peopleTab = textElement("button", t("common.people"), "meeting-side-tab");
  readonly #peoplePane = part("div", "meeting-people");
  readonly #chatPane = part("div", "meeting-chat");
  readonly #controls = part("div", "meeting-controls");
  readonly #mic = control(t("meetingRoom.mute"));
  readonly #camera = control(t("meetingRoom.stopCamera"));
  readonly #screen = control(t("meetingRoom.shareScreen"));
  readonly #hand = control(t("meetingRoom.raiseHand"));
  readonly #react = control(t("meetingRoom.react"));
  readonly #reactions = part("div", "meeting-popover meeting-reactions");
  readonly #devicesButton = control(t("meetingRoom.devices"));
  readonly #devices = part("div", "meeting-popover meeting-devices");
  readonly #liveCamera = document.createElement("select");
  readonly #liveMic = document.createElement("select");
  readonly #liveSpeaker = document.createElement("select");
  readonly #peopleButton = control(t("meetingRoom.peopleButton"));
  readonly #chatButton = control(t("meetingRoom.chatButton"));
  readonly #lock = control(t("meetingRoom.lock"));
  readonly #sound = control(t("meetingRoom.allowSound"));
  readonly #quality = textElement("span", "", "meeting-quality");
  readonly #status = textElement("span", "", "meeting-status");
  readonly #leave = textElement("button", t("meetingRoom.leave"), "btn-secondary meeting-leave");
  readonly #audio = part("div", "meeting-audio");
  readonly #menu = part("div", "context-menu");

  /** The Chat panel's place: the screen fills it (the meeting's thread). */
  get chatPane(): HTMLElement {
    return this.#chatPane;
  }

  /** Who runs it, its lock and its door - the backend's answer. */
  set manage(manage: MeetingManage) {
    this.#manage = manage;
    this.#join.textContent = manage.isLocked && !manage.isHost ? t("meetingRoom.askToJoin") : t("messageList.join");
    if (this.#room !== null) {
      this.drawControls();
      this.drawSide();
    }
  }

  /** How many of the chat's messages came since its panel was last open. */
  set chatUnread(count: number) {
    this.#chatUnread = count;
    this.drawControls();
  }

  /** Whether the Chat panel is open now (its new messages are seen). */
  get chatOpen(): boolean {
    return this.#side === "chat";
  }

  connectedCallback(): void {
    if (this.childElementCount > 0) return;
    this.classList.add("meeting-room");
    this.#previewVideo.className = "meeting-preview";
    this.#previewVideo.muted = true;
    this.#previewVideo.playsInline = true;
    this.#previewVideo.autoplay = true;
    const view = part("div", "meeting-preview-box");
    view.append(this.#previewVideo, this.#previewOff);
    const devices = part("div", "meeting-devices");
    devices.append(labelled(t("meetingRoom.camera"), this.#cameras), labelled(t("meetingRoom.microphone"), this.#mics));
    const toggles = part("div", "meeting-toggles");
    toggles.append(this.#cameraToggle, this.#micToggle);
    this.#join.type = "button";
    const side = part("div", "meeting-prejoin-side");
    side.append(devices, toggles, this.#join, this.#note);
    this.#prejoin.append(view, side);
    this.#stage.append(this.#main, this.#strip, this.#pager);

    // The panel's head: its two tabs (Chat first: it is open when one comes in) and ×.
    const sideHead = part("header", "meeting-side-head");
    const tabs = part("div", "meeting-side-tabs");
    tabs.setAttribute("role", "tablist");
    for (const [tab, side] of [[this.#chatTab, "chat"], [this.#peopleTab, "people"]] as const) {
      tab.type = "button";
      tab.setAttribute("role", "tab");
      tab.addEventListener("click", () => this.showSide(side));
      tabs.append(tab);
    }
    const closeSide = textElement("button", "×", "meeting-side-close");
    closeSide.type = "button";
    closeSide.setAttribute("aria-label", t("chatPage.closePanel"));
    closeSide.addEventListener("click", () => this.showSide(null));
    sideHead.append(tabs, closeSide);
    this.#panel.append(sideHead, this.#peoplePane, this.#chatPane);
    this.#panel.hidden = true;
    this.#body.append(this.#stage, this.#panel);

    this.#reactions.setAttribute("role", "menu");
    this.#reactions.setAttribute("aria-label", t("meetingRoom.sendReaction"));
    this.#devices.append(labelled(t("meetingRoom.camera"), this.#liveCamera), labelled(t("meetingRoom.microphone"), this.#liveMic),
      labelled(t("meetingRoom.speaker"), this.#liveSpeaker));
    const reactWrap = part("div", "meeting-pop");
    reactWrap.append(this.#react, this.#reactions);
    const devicesWrap = part("div", "meeting-pop");
    devicesWrap.append(this.#devicesButton, this.#devices);
    this.#reactions.hidden = true;
    this.#devices.hidden = true;

    this.#leave.type = "button";
    this.#controls.append(this.#mic, this.#camera, this.#screen, this.#hand, reactWrap, devicesWrap,
      this.#peopleButton, this.#chatButton, this.#lock, this.#quality, this.#status, this.#sound, this.#leave);
    this.#audio.hidden = true;
    this.#sound.hidden = true;
    this.#menu.setAttribute("role", "menu");
    this.#menu.hidden = true;
    this.append(this.#prejoin, this.#body, this.#controls, this.#audio, this.#menu);
    this.showPrejoin();
    this.drawPreview();
    this.drawToggles();
    this.#resize.observe(this.#stage); // how many small ones fit, and the large one's box

    this.#cameraToggle.addEventListener("click", () => void this.preview(!this.#cameraOn));
    this.#cameras.addEventListener("change", () => void this.preview(this.#cameraOn));
    this.#micToggle.addEventListener("click", () => {
      this.#micOn = !this.#micOn;
      this.drawToggles();
    });
    this.#join.addEventListener("click", () => {
      this.#joining = true;
      this.drawJoin();
      this.note(t("meetingRoom.joining"));
      this.dispatchEvent(new CustomEvent("join"));
    });
    // Inside, the person's own choice is kept for the next time they come in.
    this.#mic.addEventListener("click", () => void this.toggle(async (me) => {
      await me.setMicrophoneEnabled(!me.isMicrophoneEnabled);
      this.#micOn = me.isMicrophoneEnabled;
    }, t("meetingRoom.micNotChanged")));
    this.#camera.addEventListener("click", () => void this.toggle(async (me) => {
      await me.setCameraEnabled(!me.isCameraEnabled);
      this.#cameraOn = me.isCameraEnabled;
    }, t("meetingRoom.cameraNotChanged")));
    // Closing the browser's own sharing window throws: nothing is shared then.
    this.#screen.addEventListener("click", () => void this.toggle((me) => me.setScreenShareEnabled(!me.isScreenShareEnabled, { audio: true }), ""));
    this.#hand.addEventListener("click", () => void this.toggle((me) =>
      me.setAttributes({ [HAND]: handOf(me) === null ? String(Date.now()) : "" }), t("meetingRoom.handNotRaised")));
    this.#react.addEventListener("click", () => {
      this.fillReactions();
      this.pop(this.#reactions);
    });
    this.#devicesButton.addEventListener("click", () => void this.openDevices());
    this.#liveCamera.addEventListener("change", () => void this.switchDevice("videoinput", this.#liveCamera.value));
    this.#liveMic.addEventListener("change", () => void this.switchDevice("audioinput", this.#liveMic.value));
    this.#liveSpeaker.addEventListener("change", () => void this.switchDevice("audiooutput", this.#liveSpeaker.value));
    this.#peopleButton.addEventListener("click", () => this.openSide("people"));
    this.#chatButton.addEventListener("click", () => this.openSide("chat"));
    this.#lock.addEventListener("click", () => this.host(this.#manage.isLocked ? "unlock" : "lock"));
    this.#sound.addEventListener("click", () => void this.#room?.startAudio().then(() => this.drawControls()));
    this.#leave.addEventListener("click", () => void this.leave());
    // A click elsewhere closes an open pop-up (reactions, devices).
    document.addEventListener("pointerdown", (event) => {
      for (const pop of [this.#reactions, this.#devices]) {
        if (!pop.hidden && event.target instanceof Node && !pop.parentElement?.contains(event.target)) pop.hidden = true;
      }
    });
  }

  disconnectedCallback(): void {
    this.#resize.disconnect();
    this.#preview?.stop();
    void this.#room?.disconnect();
  }

  /**
   * Before going in: the camera's picture and the devices to choose from (the browser asks for them once). Join waits
   * until the camera is known, so the picture never says one thing and going in does another.
   */
  async prepare(): Promise<void> {
    this.showPrejoin();
    this.note("");
    this.#knocking = false;
    this.#joining = false;
    this.#blocked = false;
    this.#cameraState = "starting";
    this.drawPreview();
    try {
      const cameras = await Room.getLocalDevices("videoinput", true);
      const mics = await Room.getLocalDevices("audioinput", true);
      fill(this.#cameras, cameras, t("meetingRoom.noCamera"));
      fill(this.#mics, mics, t("meetingRoom.noMicrophone"));
      if (cameras.length === 0) this.#cameraOn = false;
      if (mics.length === 0) this.#micOn = false;
    } catch {
      this.#blocked = true;
      fill(this.#cameras, [], t("meetingRoom.notAllowed"));
      fill(this.#mics, [], t("meetingRoom.notAllowed"));
      this.#cameraOn = false;
      this.#micOn = false;
      this.note(t("meetingRoom.blockedNote"));
    }
    await this.preview(this.#cameraOn);
  }

  /** The meeting is locked: the person knocked and waits for a host. */
  knocking(): void {
    this.#knocking = true;
    this.#joining = false;
    this.drawJoin();
    this.note(t("meetingRoom.asking"));
  }

  /** Goes in with the pass the backend gave; url: where the media connection opens. */
  async enter(url: string, pass: string): Promise<void> {
    const room = new Room({ adaptiveStream: true, dynacast: true });
    this.#room = room;
    this.#leaving = false;
    this.listen(room);
    try {
      await room.connect(url, pass);
    } catch (error) {
      this.#room = null;
      this.back(t("meetingRoom.notJoined", { why: error instanceof Error && error.message ? error.message : t("meetingRoom.connectionFailed") }));
      return;
    }
    this.#joining = false;
    this.#knocking = false;
    const camera = this.#cameras.value;
    const mic = this.#mics.value;
    this.#preview?.stop();
    this.#preview = null;
    this.showStage();
    // The chat is open when one comes in (user decision 2026-10-27) - where it fits beside the stage. Where it would lie
    // over it (a narrow room, meeting.css), it waits closed and its button counts what came.
    this.showSide("chat");
    if (getComputedStyle(this.#panel).position === "absolute") this.showSide(null);
    try {
      await room.localParticipant.setMicrophoneEnabled(this.#micOn, mic ? { deviceId: mic } : undefined);
    } catch {
      this.status(t("meetingRoom.micNotOpened"));
    }
    try {
      await room.localParticipant.setCameraEnabled(this.#cameraOn, camera ? { deviceId: camera } : undefined);
    } catch {
      this.status(t("meetingRoom.cameraNotOpened"));
    }
    this.draw();
  }

  /** Back before the door, saying why (going in failed, a host turned them away, or the person is out again). */
  back(why: string): void {
    this.showPrejoin();
    this.#joining = false;
    this.#knocking = false;
    this.drawJoin();
    this.note(why);
  }

  private listen(room: Room): void {
    const redraw = (): void => this.drawSoon();
    room
      .on(RoomEvent.ParticipantConnected, redraw)
      .on(RoomEvent.ParticipantDisconnected, redraw)
      .on(RoomEvent.TrackSubscribed, (track) => {
        if (track.kind === Track.Kind.Audio) this.#audio.append(track.attach());
        redraw();
      })
      .on(RoomEvent.TrackUnsubscribed, (track) => {
        if (track.kind === Track.Kind.Audio) track.detach().forEach((element) => element.remove());
        redraw();
      })
      .on(RoomEvent.TrackMuted, redraw)
      .on(RoomEvent.TrackUnmuted, redraw)
      .on(RoomEvent.LocalTrackPublished, redraw)
      .on(RoomEvent.LocalTrackUnpublished, redraw)
      .on(RoomEvent.ActiveSpeakersChanged, redraw)
      .on(RoomEvent.ParticipantNameChanged, redraw)
      .on(RoomEvent.ParticipantAttributesChanged, redraw)
      .on(RoomEvent.ConnectionQualityChanged, redraw)
      .on(RoomEvent.DataReceived, (payload, participant, _kind, topic) => {
        if (topic === REACTION && participant) this.showReaction(participant, payload);
      })
      .on(RoomEvent.AudioPlaybackStatusChanged, () => this.drawControls())
      .on(RoomEvent.Reconnecting, () => this.status(t("meetingRoom.reconnecting")))
      .on(RoomEvent.Reconnected, () => this.status(""))
      .on(RoomEvent.Disconnected, (reason) => this.out(reason));
  }

  private async leave(): Promise<void> {
    this.#leaving = true;
    await this.#room?.disconnect();
  }

  // The connection closed: the person left, a host put them out, the meeting ended, or it was lost for good.
  private out(reason?: DisconnectReason): void {
    this.#room = null;
    for (const tile of this.#tiles.values()) tile.attached?.detach(tile.video);
    this.#tiles.clear();
    this.#main.replaceChildren();
    this.#strip.replaceChildren();
    this.#audio.replaceChildren();
    this.#reactions.hidden = true;
    this.#devices.hidden = true;
    this.status("");
    const why = this.#leaving ? t("meetingRoom.youLeft")
      : reason === DisconnectReason.PARTICIPANT_REMOVED ? t("meetingRoom.removed")
      : reason === DisconnectReason.ROOM_DELETED ? t("meetingRoom.meetingEnded")
      : t("meetingRoom.lost");
    this.dispatchEvent(new CustomEvent<MeetingLeft>("left", { detail: { reason: why } }));
  }

  // The camera's picture before going in (off: none). While it starts it says so, and Join waits; if it cannot start, the
  // camera is off - going in does not turn it on.
  private async preview(on: boolean): Promise<void> {
    this.#cameraOn = on;
    this.#preview?.stop();
    this.#preview = null;
    if (on) {
      this.#cameraState = "starting";
      this.drawPreview();
      this.drawToggles();
      try {
        this.#preview = await createLocalVideoTrack(this.#cameras.value ? { deviceId: this.#cameras.value } : undefined);
        this.#preview.attach(this.#previewVideo);
        this.#cameraState = "on";
      } catch {
        this.#cameraOn = false;
        this.#cameraState = "failed";
      }
    } else {
      this.#cameraState = this.#blocked ? "blocked" : this.#cameras.disabled ? "none" : "off";
    }
    this.drawPreview();
    this.drawToggles();
  }

  // What the picture's place says: exactly the camera's state (the one going in uses).
  private drawPreview(): void {
    const words: Record<CameraState, string> = {
      starting: t("meetingRoom.cameraStarting"),
      on: "",
      off: t("meetingRoom.cameraOff"),
      failed: t("meetingRoom.cameraFailed"),
      none: t("meetingRoom.cameraNone"),
      blocked: t("meetingRoom.cameraBlocked"),
    };
    const on = this.#cameraState === "on";
    this.#previewVideo.hidden = !on;
    this.#previewOff.hidden = on;
    this.#previewOff.textContent = words[this.#cameraState] ?? "";
    this.drawJoin();
  }

  // Join waits while the camera starts, while it is knocking and while it is going in.
  private drawJoin(): void {
    this.#join.disabled = this.#cameraState === "starting" || this.#knocking || this.#joining;
  }

  private async toggle(change: (me: Room["localParticipant"]) => Promise<unknown>, failure: string): Promise<void> {
    const me = this.#room?.localParticipant;
    if (!me) return;
    try {
      await change(me);
      this.status(""); // it worked: an earlier "could not" is no longer true
    } catch {
      if (failure) this.status(failure);
    }
    this.drawSoon();
  }

  // ---- Reactions: sent on the data topic, shown over the sender for a moment, kept nowhere ----

  private async sendReaction(emoji: string): Promise<void> {
    this.#reactions.hidden = true;
    const room = this.#room;
    if (room === null) return;
    try {
      await room.localParticipant.publishData(new TextEncoder().encode(JSON.stringify({ emoji })), { reliable: false, topic: REACTION });
    } catch {
      this.status(t("meetingRoom.reactionNotSent"));
      return;
    }
    this.float(room.localParticipant.identity, emoji);
  }

  // The reactions are the screen's (offerReactions, from the meeting's answer): filled when first opened.
  private fillReactions(): void {
    if (this.#reactions.childElementCount > 0) return;
    this.#reactions.append(...offeredReactions().map((emoji) => {
      const button = textElement("button", emoji, "meeting-emoji");
      button.type = "button";
      button.setAttribute("aria-label", t("meetingRoom.sendEmoji", { emoji }));
      button.addEventListener("click", () => void this.sendReaction(emoji));
      return button;
    }));
  }

  // Only the reactions offered are shown (a message from elsewhere could hold anything).
  private showReaction(participant: Participant, payload: Uint8Array): void {
    try {
      const sent: unknown = JSON.parse(new TextDecoder().decode(payload));
      const emoji = typeof sent === "object" && sent !== null ? (sent as Record<string, unknown>)["emoji"] : null;
      if (typeof emoji === "string" && offeredReactions().includes(emoji)) this.float(participant.identity, emoji);
    } catch {
      // not a reaction of ours
    }
  }

  // Over the sender's place when it is shown; else over the stage, with their name.
  private float(identity: string, emoji: string): void {
    const tile = this.#tiles.get(identity);
    const sign = textElement("span", emoji, "meeting-reaction");
    if (tile) {
      tile.figure.append(sign);
    } else {
      const name = this.#room?.getParticipantByIdentity(identity)?.name ?? "";
      sign.textContent = name ? `${emoji} ${name}` : emoji;
      sign.classList.add("is-away");
      this.#stage.append(sign);
    }
    window.setTimeout(() => sign.remove(), REACTION_MS);
  }

  // ---- Devices while in it ----

  private async openDevices(): Promise<void> {
    const room = this.#room;
    if (room === null) return;
    this.pop(this.#devices);
    if (this.#devices.hidden) return;
    try {
      fill(this.#liveCamera, await Room.getLocalDevices("videoinput"), t("meetingRoom.noCamera"));
      fill(this.#liveMic, await Room.getLocalDevices("audioinput"), t("meetingRoom.noMicrophone"));
      const speakers = "setSinkId" in HTMLMediaElement.prototype ? await Room.getLocalDevices("audiooutput") : [];
      fill(this.#liveSpeaker, speakers, t("meetingRoom.browsersOwn"));
      this.#liveSpeaker.closest("label")?.toggleAttribute("hidden", speakers.length === 0);
      this.#liveCamera.value = room.getActiveDevice("videoinput") ?? this.#liveCamera.value;
      this.#liveMic.value = room.getActiveDevice("audioinput") ?? this.#liveMic.value;
      this.#liveSpeaker.value = room.getActiveDevice("audiooutput") ?? this.#liveSpeaker.value;
    } catch {
      this.status(t("meetingRoom.devicesNotListed"));
    }
  }

  private async switchDevice(kind: MediaDeviceKind, deviceId: string): Promise<void> {
    if (!this.#room || deviceId === "") return;
    try {
      await this.#room.switchActiveDevice(kind, deviceId);
    } catch {
      this.status(t("meetingRoom.deviceNotUsed"));
    }
  }

  private pop(popup: HTMLElement): void {
    const open = popup.hidden;
    this.#reactions.hidden = true;
    this.#devices.hidden = true;
    popup.hidden = !open;
  }

  // ---- The side panel: its people, its chat ----

  // A control's button: the same one again closes the panel.
  private openSide(side: "people" | "chat" | null): void {
    this.showSide(this.#side === side ? null : side);
  }

  private showSide(side: "people" | "chat" | null): void {
    this.#side = side;
    this.#panel.hidden = side === null;
    if (side === "chat") this.dispatchEvent(new CustomEvent("chat"));
    this.drawSide();
    this.drawControls();
  }

  private host(action: MeetingHostAction["action"], userId?: string): void {
    this.dispatchEvent(new CustomEvent<MeetingHostAction>("host", { detail: userId ? { action, userId } : { action } }));
  }

  private drawSide(): void {
    this.#peoplePane.hidden = this.#side !== "people";
    this.#chatPane.hidden = this.#side !== "chat";
    const count = this.#room === null ? 0 : this.#room.remoteParticipants.size + 1;
    this.#chatTab.textContent = t("menu.chat");
    this.#peopleTab.textContent = count > 0 ? t("meetingRoom.peopleCount", { count }) : t("common.people");
    for (const [tab, side] of [[this.#chatTab, "chat"], [this.#peopleTab, "people"]] as const) {
      tab.setAttribute("aria-selected", String(this.#side === side));
      tab.classList.toggle("is-active", this.#side === side);
    }
    if (this.#side === "people") this.drawPeople();
  }

  // The door (a host), then everyone: the raised hands first in the order they went up, then by name.
  private drawPeople(): void {
    const room = this.#room;
    if (room === null) return;
    const parts: HTMLElement[] = [];
    const manage = this.#manage;
    if (manage.isHost && manage.knocking.length > 0) {
      const door = part("section", "meeting-door");
      door.append(textElement("h3", t("meetingRoom.waiting", { count: manage.knocking.length })));
      for (const person of manage.knocking) {
        const row = part("div", "meeting-person");
        const letIn = textElement("button", t("meetingRoom.letIn"), "btn-primary");
        letIn.type = "button";
        letIn.addEventListener("click", () => this.host("let-in", person.id ?? ""));
        const away = textElement("button", t("meetingRoom.turnAway"), "btn-secondary");
        away.type = "button";
        away.addEventListener("click", () => this.host("turn-away", person.id ?? ""));
        row.append(avatar(person.name, person.id), textElement("span", person.name ?? "", "meeting-person-name"), letIn, away);
        door.append(row);
      }
      parts.push(door);
    }
    if (manage.isHost) {
      const actions = part("div", "meeting-host-actions");
      const muteAll = textElement("button", t("meetingRoom.muteEveryone"), "btn-secondary");
      muteAll.type = "button";
      muteAll.addEventListener("click", () => this.host("mute-all"));
      actions.append(muteAll);
      parts.push(actions);
    }
    const everyone: Participant[] = [room.localParticipant, ...room.remoteParticipants.values()];
    const raised = everyone.filter((p) => handOf(p) !== null).sort((a, b) => (handOf(a) ?? 0) - (handOf(b) ?? 0));
    const rest = everyone.filter((p) => handOf(p) === null).sort((a, b) => nameOf(a).localeCompare(nameOf(b)));
    const list = part("ul", "meeting-people-list");
    list.append(...[...raised, ...rest].map((p) => this.personRow(p, raised.indexOf(p))));
    parts.push(list);
    this.#peoplePane.replaceChildren(...parts);
  }

  private personRow(participant: Participant, handAt: number): HTMLLIElement {
    const row = document.createElement("li");
    row.className = "meeting-person";
    const name = part("span", "meeting-person-name");
    name.append(participant.isLocal ? t("meetingRoom.you", { name: nameOf(participant) }) : nameOf(participant));
    if (this.isHostId(participant.identity)) name.append(" ", textElement("span", t("meetingRoom.host"), "meeting-host-badge"));
    row.append(avatar(nameOf(participant), participant.identity), name);
    if (handAt >= 0) row.append(textElement("span", `✋ ${handAt + 1}`, "meeting-hand"));
    const mic = textElement("span", participant.isMicrophoneEnabled ? "🎤" : "🔇", "meeting-mic");
    mic.title = participant.isMicrophoneEnabled ? t("meetingRoom.micOn") : t("meetingRoom.muted");
    row.append(mic, quality(participant));
    if (this.#manage.isHost && !participant.isLocal) {
      const more = textElement("button", "⋯", "btn-link meeting-person-more");
      more.type = "button";
      more.setAttribute("aria-label", t("meetingRoom.whatToDo", { name: nameOf(participant) }));
      more.setAttribute("aria-haspopup", "menu");
      more.addEventListener("click", () => {
        const box = more.getBoundingClientRect();
        const id = participant.identity;
        showMenu(this.#menu, box.left, box.bottom + 4, [
          ...(participant.isMicrophoneEnabled ? [{ label: t("meetingRoom.mute"), run: () => this.host("mute", id) }] : []),
          ...(handAt >= 0 ? [{ label: t("meetingRoom.lowerHandMenu"), run: () => this.host("lower-hand", id) }] : []),
          { label: t("meetingRoom.removeFromMeeting"), run: () => this.host("remove", id) },
        ]);
      });
      row.append(more);
    }
    return row;
  }

  private isHostId(identity: string): boolean {
    return this.#manage.hosts.some((id) => id.toLowerCase() === identity.toLowerCase());
  }

  // ---- The stage ----

  private drawSoon(): void {
    if (this.#drawing) return;
    this.#drawing = requestAnimationFrame(() => {
      this.#drawing = 0;
      this.draw();
    });
  }

  // A shared screen large (its sharer among the small ones); else the one speaking - the last one large stays until
  // someone else speaks -, else the first other person, else the caller.
  private draw(): void {
    const room = this.#room;
    if (room === null) return;
    const others = [...room.remoteParticipants.values()];
    const everyone: Participant[] = [room.localParticipant, ...others];
    const sharing = everyone.find((p) => p.isScreenShareEnabled);
    const speaker = room.activeSpeakers.find((p) => !p.isLocal);
    const kept = others.find((p) => p.identity === this.#large);
    const large = sharing ? null : speaker ?? kept ?? others[0] ?? room.localParticipant;
    if (large) this.#large = large.identity;
    const small = everyone.filter((p) => p !== large);
    const perPage = this.perPage();
    const pages = Math.max(1, Math.ceil(small.length / perPage));
    this.#page = Math.min(this.#page, pages - 1);
    const shown = new Set<string>();
    const main = sharing
      ? this.tile(`${sharing.identity}:screen`, sharing, Track.Source.ScreenShare)
      : this.tile(large!.identity, large!, Track.Source.Camera);
    shown.add(main.key);
    this.#main.replaceChildren(main.tile.figure);
    this.#strip.replaceChildren(...small.slice(this.#page * perPage, (this.#page + 1) * perPage).map((p) => {
      const placed = this.tile(p.identity, p, Track.Source.Camera);
      shown.add(placed.key);
      return placed.tile.figure;
    }));
    // The ones not shown let go of their pictures: the media server stops sending them.
    for (const [key, tile] of this.#tiles) {
      if (shown.has(key)) continue;
      tile.attached?.detach(tile.video);
      this.#tiles.delete(key);
    }
    this.drawPager(pages);
    this.drawControls();
    this.drawSide(); // the People tab's count; the list when it is open
  }

  // As many small ones as fit side by side at their least width (--meeting-small-min-width, meeting.css), at most PER_PAGE:
  // a narrow stage shows fewer on a page, never thinner ones.
  private perPage(): number {
    const least = parseFloat(getComputedStyle(this).getPropertyValue("--meeting-small-min-width"));
    const gap = parseFloat(getComputedStyle(this.#strip).columnGap) || 0;
    const width = this.#stage.clientWidth;
    if (!(least > 0) || width === 0) return PER_PAGE;
    return Math.max(1, Math.min(PER_PAGE, Math.floor((width + gap) / (least + gap))));
  }

  private tile(key: string, participant: Participant, source: Track.Source): { key: string; tile: Tile } {
    let tile = this.#tiles.get(key);
    if (tile === undefined) {
      const figure = part("figure", "meeting-tile");
      const video = document.createElement("video");
      video.autoplay = true;
      video.playsInline = true;
      video.muted = true;
      const face = avatar(nameOf(participant), participant.identity);
      face.classList.add("meeting-face");
      const caption = document.createElement("figcaption");
      const signs = part("div", "meeting-signs");
      figure.append(video, face, caption, signs);
      tile = { figure, video, face, caption, signs, attached: null };
      this.#tiles.set(key, tile);
    }
    const publication = participant.getTrackPublication(source);
    const track: Track | null = publication && !publication.isMuted ? publication.videoTrack ?? null : null;
    if (track !== tile.attached) {
      tile.attached?.detach(tile.video);
      track?.attach(tile.video);
      tile.attached = track;
    }
    const screen = source === Track.Source.ScreenShare;
    tile.video.hidden = track === null;
    tile.face.hidden = track !== null;
    tile.figure.classList.toggle("is-screen", screen);
    tile.figure.classList.toggle("is-me", participant.isLocal && !screen);
    tile.figure.classList.toggle("is-speaking", participant.isSpeaking && !screen);
    const name = participant.isLocal ? t("meetingRoom.you", { name: nameOf(participant) }) : nameOf(participant);
    tile.caption.textContent = screen ? t("meetingRoom.screenOf", { name }) : participant.isMicrophoneEnabled ? name : t("meetingRoom.mutedName", { name });
    const signs: HTMLElement[] = [];
    if (!screen && handOf(participant) !== null) signs.push(textElement("span", "✋", "meeting-hand"));
    if (!screen) signs.push(quality(participant));
    tile.signs.replaceChildren(...signs);
    return { key, tile };
  }

  private drawPager(pages: number): void {
    this.#pager.hidden = pages <= 1;
    if (pages <= 1) {
      this.#pager.replaceChildren();
      return;
    }
    const back = control("‹");
    back.setAttribute("aria-label", t("meetingRoom.previousPage"));
    back.disabled = this.#page === 0;
    back.addEventListener("click", () => {
      this.#page -= 1;
      this.draw();
    });
    const next = control("›");
    next.setAttribute("aria-label", t("meetingRoom.nextPage"));
    next.disabled = this.#page >= pages - 1;
    next.addEventListener("click", () => {
      this.#page += 1;
      this.draw();
    });
    this.#pager.replaceChildren(back, textElement("span", `${this.#page + 1} / ${pages}`), next);
  }

  private drawControls(): void {
    const room = this.#room;
    if (room === null) return;
    const me = room.localParticipant;
    this.#mic.textContent = me.isMicrophoneEnabled ? t("meetingRoom.mute") : t("meetingRoom.unmute");
    this.#mic.classList.toggle("is-off", !me.isMicrophoneEnabled);
    this.#camera.textContent = me.isCameraEnabled ? t("meetingRoom.stopCamera") : t("meetingRoom.startCamera");
    this.#camera.classList.toggle("is-off", !me.isCameraEnabled);
    this.#screen.textContent = me.isScreenShareEnabled ? t("meetingRoom.stopSharing") : t("meetingRoom.shareScreen");
    const raised = handOf(me) !== null;
    this.#hand.textContent = raised ? t("meetingRoom.lowerHand") : t("meetingRoom.raiseHand");
    this.#hand.classList.toggle("is-on", raised);
    this.#hand.setAttribute("aria-pressed", String(raised));
    this.#sound.hidden = room.canPlaybackAudio;
    this.#peopleButton.textContent = t("meetingRoom.peopleButtonCount", { count: room.remoteParticipants.size + 1 });
    this.#peopleButton.classList.toggle("is-on", this.#side === "people");
    this.#peopleButton.setAttribute("aria-pressed", String(this.#side === "people"));
    this.#chatButton.replaceChildren(t("meetingRoom.chatButton"));
    if (this.#chatUnread > 0 && this.#side !== "chat") this.#chatButton.append(textElement("span", String(this.#chatUnread), "meeting-unread"));
    this.#chatButton.classList.toggle("is-on", this.#side === "chat");
    this.#chatButton.setAttribute("aria-pressed", String(this.#side === "chat"));
    this.#lock.hidden = !this.#manage.isHost;
    this.#lock.textContent = this.#manage.isLocked ? t("meetingRoom.locked") : t("meetingRoom.lock");
    this.#lock.title = this.#manage.isLocked ? t("meetingRoom.lockedHint") : t("meetingRoom.lockHint");
    this.#lock.classList.toggle("is-on", this.#manage.isLocked);
    this.#lock.setAttribute("aria-pressed", String(this.#manage.isLocked));
    this.#quality.replaceChildren(quality(me));
    const weak = me.connectionQuality === ConnectionQuality.Poor || me.connectionQuality === ConnectionQuality.Lost;
    this.#status.textContent = weak ? t("meetingRoom.weak") : this.#status.dataset["said"] ?? "";
  }

  // Before going in the buttons say what they do, as inside (Stop camera / Start camera, Mute / Unmute); red: it is off.
  private drawToggles(): void {
    this.#cameraToggle.textContent = this.#cameraOn ? t("meetingRoom.stopCamera") : t("meetingRoom.startCamera");
    this.#cameraToggle.classList.toggle("is-off", !this.#cameraOn);
    this.#cameraToggle.disabled = this.#cameras.disabled || this.#cameraState === "starting";
    this.#micToggle.textContent = this.#micOn ? t("meetingRoom.mute") : t("meetingRoom.unmute");
    this.#micToggle.classList.toggle("is-off", !this.#micOn);
    this.#micToggle.title = this.#micOn ? t("meetingRoom.yourMicOn") : t("meetingRoom.yourMicOff");
    this.#micToggle.disabled = this.#mics.disabled;
  }

  private showPrejoin(): void {
    this.#prejoin.hidden = false;
    this.#body.hidden = true;
    this.#controls.hidden = true;
  }

  private showStage(): void {
    this.#prejoin.hidden = true;
    this.#body.hidden = false;
    this.#controls.hidden = false;
  }

  private note(text: string): void {
    this.#note.textContent = text;
    this.#note.hidden = text === "";
  }

  private status(text: string): void {
    this.#status.dataset["said"] = text;
    this.#status.textContent = text;
  }
}

// When the person's hand went up (null: it is down).
function handOf(participant: Participant): number | null {
  const raised = Number(participant.attributes[HAND] ?? "");
  return Number.isFinite(raised) && raised > 0 ? raised : null;
}

function nameOf(participant: Participant): string {
  return participant.name || (participant.isLocal ? t("meetingRoom.youAlone") : t("chatPage.someone"));
}

// A person's connection as three bars (the media server measures it).
function quality(participant: Participant): HTMLElement {
  const bars = part("span", "meeting-bars");
  const level = participant.connectionQuality;
  bars.dataset["quality"] = level;
  const said = QUALITY[level];
  bars.title = said ? t(said) : t("meetingRoom.notMeasured");
  bars.setAttribute("aria-label", bars.title);
  bars.setAttribute("role", "img");
  bars.append(part("i", ""), part("i", ""), part("i", ""));
  return bars;
}

function part<K extends keyof HTMLElementTagNameMap>(tag: K, className: string): HTMLElementTagNameMap[K] {
  const element = document.createElement(tag);
  if (className) element.className = className;
  return element;
}

function control(label: string): HTMLButtonElement {
  const button = textElement("button", label, "btn-secondary");
  button.type = "button";
  return button;
}

function labelled(text: string, select: HTMLSelectElement): HTMLElement {
  const label = document.createElement("label");
  label.append(text, select);
  return label;
}

// A device list (the browser names them once it was allowed to use them).
function fill(select: HTMLSelectElement, devices: readonly MediaDeviceInfo[], none: string): void {
  select.replaceChildren(...devices.map((device, index) => {
    const option = document.createElement("option");
    option.value = device.deviceId;
    option.textContent = device.label || t("meetingRoom.device", { number: index + 1 });
    return option;
  }));
  if (devices.length === 0) {
    const option = document.createElement("option");
    option.value = "";
    option.textContent = none;
    select.append(option);
  }
  select.disabled = devices.length === 0;
}

customElements.define("bpm-meeting-room", MeetingRoom);
