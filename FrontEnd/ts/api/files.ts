import { post, upload } from "./http.js";
import type { FileCheckDto, UploadedFileDto } from "./types.js";

// Uploading a file: the answer is its Id, its name and a short-lived link to show it. The Id goes into the form (or a
// chat message); reading a file is only ever by such a link.
export function uploadFile(file: File): Promise<UploadedFileDto> {
  return upload<UploadedFileDto>("Files", file);
}

/** Any file but programs and scripts: a form's Files field, a chat message, a ticket (a picture is still shown). */
export function uploadAttachment(file: File): Promise<UploadedFileDto> {
  return upload<UploadedFileDto>("Files?attachment=true", file);
}

/** Administration → Files: every file's content is in the store and unchanged (it reads every file; it can take a while). */
export function checkFiles(): Promise<FileCheckDto> {
  return post<FileCheckDto>("Files/Check", {});
}
