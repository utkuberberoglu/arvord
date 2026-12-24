/// A text as a search compares it: lower case, and I, İ, ı and i one letter (as the server's SearchText has it) - "is"
/// finds "İsmail".
String searchFold(String text) => text.toLowerCase().replaceAll('̇', '').replaceAll('ı', 'i');

/// The words typed in a search box, folded; a text matches when it holds every one.
List<String> searchWords(String typed) => searchFold(typed).split(RegExp(r'\s+')).where((w) => w.isNotEmpty).toList();
