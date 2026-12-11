// What the server says about itself before anyone signs in (GET api/Info, open to anyone): its version, the phone app's
// contract, and its one address (Server:Address) - or what to fill in when there is none.
import { get } from "./http.js";
import type { InfoDto } from "./types.js";

export function getInfo(): Promise<InfoDto> {
  return get<InfoDto>("Info");
}
