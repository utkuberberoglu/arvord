import 'dart:io';

import 'package:flutter/foundation.dart';

import 'api/api_client.dart';
import 'api/models.g.dart';
import 'company.dart';

/// Everyone's picture (user decision 2026-10-29; GET api/People/Photos): the one list every avatar is drawn from - asked
/// for at sign-in, again when someone's changes ("person.photo") or the live connection comes back. A picture's link is
/// lasting (a new picture is a new link), so the image is kept once loaded.
class PeoplePhotos extends ChangeNotifier {
  PeoplePhotos(this.api, this.company);

  final ApiClient api;
  final Company company;
  Map<String, Uri> _photos = const {};

  /// The person's picture, when they have one.
  Uri? of(String? userId) => userId == null ? null : _photos[userId];

  Future<void> load() async {
    try {
      _take(PeoplePhotosDto.fromJson(await api.getObject('People/Photos')));
    } on ApiException {
      // the avatars keep what they had: initials, or the pictures known so far
    }
  }

  /// The person's own picture: a file they uploaded (POST api/Files); the answer is everyone's.
  Future<void> setMine(String fileId) async =>
      _take(PeoplePhotosDto.fromJson((await api.put('Me/Photo', SetPhotoRequest(fileId: fileId).toJson())) as Map<String, dynamic>));

  Future<void> removeMine() async => _take(PeoplePhotosDto.fromJson((await api.delete('Me/Photo')) as Map<String, dynamic>));

  /// Uploads a prepared picture (Profile) and makes it the person's own.
  Future<void> uploadMine(File picture) async {
    final uploaded = UploadedFileDto.fromJson((await api.upload('Files', picture, name: 'picture.jpg')) as Map<String, dynamic>);
    await setMine(uploaded.id);
  }

  void clear() {
    _photos = const {};
    notifyListeners();
  }

  void _take(PeoplePhotosDto answer) {
    _photos = {for (final photo in answer.photos) photo.userId: company.serverUrl.resolve(photo.url)};
    notifyListeners();
  }
}
