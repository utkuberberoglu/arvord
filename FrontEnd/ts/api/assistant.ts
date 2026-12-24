import { del, get, post, put } from "./http.js";
import type { AssistantCodeDto, AssistantStatusDto } from "./types.js";

// Administration → Assistant: the assistant's computers (each write answers the whole page).

export const getAssistant = (): Promise<AssistantStatusDto> => get<AssistantStatusDto>("Assistant");

export const newAssistantCode = (): Promise<AssistantCodeDto> => post<AssistantCodeDto>("Assistant/Code", {});

export const switchMachine = (id: string, isOn: boolean): Promise<AssistantStatusDto> =>
  put<AssistantStatusDto>(`Assistant/Machines/${id}/On`, { isOn });

export const chooseModel = (id: string, model: string): Promise<AssistantStatusDto> =>
  put<AssistantStatusDto>(`Assistant/Machines/${id}/Model`, { model });

export const removeModel = (id: string, name: string): Promise<AssistantStatusDto> =>
  del<AssistantStatusDto>(`Assistant/Machines/${id}/Models?name=${encodeURIComponent(name)}`);

export const testMachine = (id: string): Promise<AssistantStatusDto> => post<AssistantStatusDto>(`Assistant/Machines/${id}/Test`, {});

export const removeMachine = (id: string): Promise<AssistantStatusDto> => del<AssistantStatusDto>(`Assistant/Machines/${id}`);
