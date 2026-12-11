import 'dart:async';

import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../app_services.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'chat_hub.dart';
import 'chat_look.dart';
import 'chat_strings.dart';

/// A person seen in the chat (a mention tapped, a member): the initials with their status, their name and position,
/// and Message - the conversation with them, the one there is or a new one.
Future<void> showPersonSheet(BuildContext context, {required String personId, required String name}) => showModalBottomSheet<void>(
  context: context,
  builder: (_) => _PersonSheet(personId: personId, name: name),
);

/// The conversation with one person, to open: POST Chat/Direct gives the one there is, or a new one. Null - and why, in
/// a snackbar - when it cannot be opened.
Future<String?> directWith(BuildContext context, String personId) async {
  try {
    return (await ChatHub.of(context).api.openDirect([personId])).channel?.id;
  } on ApiException catch (e) {
    if (context.mounted) showSnack(context, e.message, tone: Tone.danger);
    return null;
  }
}

/// The person's conversation with the assistant, to open: POST Chat/Assistant. Null - and a snackbar - when it cannot be
/// opened.
Future<String?> assistantConversation(BuildContext context) async {
  try {
    return (await ChatHub.of(context).api.openAssistant()).channel?.id;
  } on ApiException catch (e) {
    if (context.mounted) showSnack(context, e.message, tone: Tone.danger);
    return null;
  }
}

class _PersonSheet extends StatefulWidget {
  const _PersonSheet({required this.personId, required this.name});
  final String personId;
  final String name;

  @override
  State<_PersonSheet> createState() => _PersonSheetState();
}

class _PersonSheetState extends State<_PersonSheet> {
  bool _opening = false;
  bool _asked = false;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_asked) return;
    _asked = true;
    // The position comes with the picker; the sheet shows without it until then.
    unawaited(ChatHub.of(context).picker().then((_) {}, onError: (_) {}));
  }

  // The sheet goes first: the conversation opens on the tab's stack, where the sheet is too.
  Future<void> _message() async {
    setState(() => _opening = true);
    final id = await directWith(context, widget.personId);
    if (!mounted) return;
    if (id == null) {
      setState(() => _opening = false);
      return;
    }
    final navigation = AppServices.of(context).navigation;
    Navigator.of(context).pop();
    navigation.openConversation(id);
  }

  @override
  Widget build(BuildContext context) {
    final hub = ChatHub.of(context);
    final text = Theme.of(context).textTheme;
    return SafeArea(
      child: Padding(
        padding: const EdgeInsets.fromLTRB(BpmTokens.edge, 0, BpmTokens.edge, BpmTokens.edge),
        child: ListenableBuilder(
          listenable: hub,
          builder: (context, _) {
            final status = hub.presenceOf(widget.personId);
            final detail = hub.detailOf(widget.personId);
            return Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Row(
                  children: [
                    PersonAvatar(name: widget.name, userId: widget.personId, size: ChatLook.headingAvatar, presence: status),
                    const SizedBox(width: BpmTokens.lg),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(widget.name, style: text.headlineSmall),
                          if (detail.isNotEmpty) Text(detail, style: text.bodySmall),
                          Text(
                            S.presence(status),
                            style: text.bodySmall?.copyWith(color: status == 'Away' ? BpmTokens.attentionInk : null),
                          ),
                        ],
                      ),
                    ),
                  ],
                ),
                if (widget.personId != hub.userId) ...[
                  const SizedBox(height: BpmTokens.lg),
                  FilledButton(
                    onPressed: _opening ? null : _message,
                    child: _opening
                        ? const SizedBox.square(dimension: 18, child: CircularProgressIndicator(strokeWidth: 2))
                        : const Text(C.message),
                  ),
                ],
              ],
            );
          },
        ),
      ),
    );
  }
}
