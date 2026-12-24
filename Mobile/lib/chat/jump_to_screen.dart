import 'dart:async';

import 'package:flutter/material.dart';

import '../api/models.g.dart';
import '../app_services.dart';
import '../ui/ui.dart';
import 'chat_hub.dart';
import 'chat_parts.dart';
import 'chat_strings.dart';
import 'conversation_rows.dart';
import 'hits_screen.dart';
import 'person_sheet.dart';

/// The chat's one search (EXPERIENCE.md §9; Sally, 2026-10-31, as on the web): while the field has words, the assistant and
/// the person's channels and conversations whose name has them, then anyone in the company (at most 20), and last the
/// search for those words in the messages; Enter takes the first row. What it finds by name is the list's own answer
/// (ChatDto) - nothing is asked of the server until something is chosen.
class JumpToScreen extends StatefulWidget {
  const JumpToScreen({super.key, required this.chat});
  final ChatDto chat;

  @override
  State<JumpToScreen> createState() => _JumpToScreenState();
}

class _JumpToScreenState extends State<JumpToScreen> {
  final _words = TextEditingController();
  String? _opening;

  static const _mostPeople = 20;
  static const _assistant = 'assistant';

  @override
  void initState() {
    super.initState();
    _words.addListener(() => setState(() {}));
  }

  @override
  void dispose() {
    _words.dispose();
    super.dispose();
  }

  List<String> get _typed => searchFold(_words.text.trim()).split(RegExp(r'\s+')).where((w) => w.isNotEmpty).toList();

  bool _fits(String text, List<String> words) {
    final folded = searchFold(text);
    return words.every(folded.contains);
  }

  void _openConversation(String channelId) {
    final navigation = AppServices.of(context).navigation;
    Navigator.of(context).pop();
    navigation.openConversation(channelId);
  }

  Future<void> _openPerson(String personId) async {
    setState(() => _opening = personId);
    final id = await directWith(context, personId);
    if (!mounted) return;
    setState(() => _opening = null);
    if (id != null) _openConversation(id);
  }

  Future<void> _openAssistant() async {
    if (_opening != null) return;
    setState(() => _opening = _assistant);
    final id = await assistantConversation(context);
    if (!mounted) return;
    setState(() => _opening = null);
    if (id != null) _openConversation(id);
  }

  void _searchMessages(String words) {
    unawaited(Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => SearchScreen(words: words))));
  }

  @override
  Widget build(BuildContext context) {
    final hub = ChatHub.of(context);
    final words = _typed;
    final asked = _words.text.trim();
    final assistant = widget.chat.assistant;
    final showsAssistant = assistant != null && words.isNotEmpty && _fits(assistant.name, words);
    final conversations = words.isEmpty
        ? const <ChatChannelItemDto>[]
        : [...widget.chat.channels, ...widget.chat.directs].where((c) => _fits(c.name, words)).toList();
    final people = words.isEmpty
        ? const <PersonOptionDto>[]
        : widget.chat.people.where((p) => _fits('${p.name} ${p.detail}', words)).take(_mostPeople).toList();
    void openFirst() {
      if (words.isEmpty) return;
      if (showsAssistant) {
        unawaited(_openAssistant());
      } else if (conversations.isNotEmpty) {
        _openConversation(conversations.first.id);
      } else if (people.isEmpty) {
        _searchMessages(asked);
      } else if (_opening == null) {
        unawaited(_openPerson(people.first.id));
      }
    }

    return Scaffold(
      appBar: const PushedBar(title: C.search),
      body: Column(
        children: [
          Padding(
            padding: const EdgeInsets.all(BpmTokens.edge),
            child: ChatSearchField(controller: _words, hint: C.searchLabel, autofocus: true, onSubmitted: (_) => openFirst()),
          ),
          Expanded(
            child: words.isEmpty
                ? const EmptyState(C.searchHint)
                : ListView(
                    children: [
                      if (showsAssistant)
                        ConversationRow(
                          item: assistant,
                          presence: hub.presenceOf(assistant.personId),
                          onTap: () => unawaited(_openAssistant()),
                        ),
                      for (final item in conversations)
                        ConversationRow(
                          item: item,
                          presence: item.personId == null ? null : hub.presenceOf(item.personId),
                          onTap: () => _openConversation(item.id),
                        ),
                      for (final person in people)
                        PersonRow(
                          person: person,
                          presence: hub.presenceOf(person.id),
                          busy: _opening == person.id,
                          onTap: _opening == null ? () => unawaited(_openPerson(person.id)) : null,
                        ),
                      ListTile(
                        leading: const Icon(Icons.search_rounded, color: BpmTokens.textMuted),
                        title: Text(C.searchFor(asked)),
                        onTap: () => _searchMessages(asked),
                      ),
                    ],
                  ),
          ),
        ],
      ),
    );
  }
}
