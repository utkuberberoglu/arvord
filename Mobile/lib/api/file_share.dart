import 'dart:io';

import 'package:path_provider/path_provider.dart';
import 'package:share_plus/share_plus.dart';

import 'api_client.dart';

/// A file from the server offered to the phone's share sheet (which is also where it is saved or opened): fetched with
/// the person's session, kept in the app's temporary folder under the name the server gave. The one way a report's
/// download, a chat file and a picture leave the app.
Future<void> shareDownload(ApiClient api, Uri address, {String method = 'GET', Object? body}) async {
  final got = await api.download(method, address, body: body);
  final folder = await getTemporaryDirectory();
  final saved = File('${folder.path}/${got.fileName.replaceAll(RegExp(r'[\/:*?"<>|]'), '_')}');
  await saved.writeAsBytes(got.bytes);
  await SharePlus.instance.share(ShareParams(files: [XFile(saved.path, mimeType: got.contentType)]));
}
