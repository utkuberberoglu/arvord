import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../ui/ui.dart';
import 'ticket_parts.dart';
import 'tickets_strings.dart';

/// Writing a ticket's description or a comment (EXPERIENCE.md §11): a full screen for the text with, after "@", the
/// people who can be mentioned over the keyboard. The action sends the text with each mention as <@Id>; the answer -
/// the ticket as it is now - goes back to the ticket screen. A refusal is shown as the server words it and the text
/// stays; leaving with changes asks first. The phone writes plain text (the server keeps it so); a text with formatting
/// (a rich document, [RichDocument.isDocument]) opens read only with a note: it is changed on the web.
class TicketEditor extends StatefulWidget {
  const TicketEditor({
    super.key,
    required this.title,
    required this.ticket,
    required this.action,
    required this.send,
    this.initial = '',
    this.hint,
  });

  final String title;
  final TicketDto ticket;
  final String action;
  final Future<TicketDto> Function(String body) send;

  /// The text as it is stored (a mention as <@Id>).
  final String initial;
  final String? hint;

  @override
  State<TicketEditor> createState() => _TicketEditorState();
}

class _TicketEditorState extends State<TicketEditor> {
  final _draft = MentionDraft();
  late final String _start = Mentions.plain(widget.initial, widget.ticket.mentions);
  late final _text = TextEditingController(text: _start);
  bool _busy = false;

  @override
  void initState() {
    super.initState();
    _draft.know(widget.ticket.mentions);
  }

  @override
  void dispose() {
    _text.dispose();
    super.dispose();
  }

  Future<void> _send() async {
    setState(() => _busy = true);
    try {
      final ticket = await widget.send(_draft.tokens(_text.text).trim());
      if (mounted) Navigator.of(context).pop(ticket);
    } on ApiException catch (e) {
      await HapticFeedback.heavyImpact();
      if (mounted) showSnack(context, e.message, tone: Tone.danger);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _leave() async {
    final discard = await confirmStep(context, title: Tk.discardAsk, line: Tk.discardLine, action: Tk.discard, keep: Tk.keepEditing);
    if (discard && mounted) Navigator.of(context).pop();
  }

  @override
  Widget build(BuildContext context) {
    if (RichDocument.isDocument(widget.initial)) return _readOnly();
    final text = Theme.of(context).textTheme;
    return ListenableBuilder(
      listenable: _text,
      builder: (context, _) => PopScope(
        canPop: _text.text == _start,
        onPopInvokedWithResult: (didPop, _) {
          if (!didPop && !_busy) unawaited(_leave());
        },
        child: Scaffold(
          backgroundColor: BpmTokens.surface,
          appBar: PushedBar(
            title: widget.title,
            subtitle: widget.ticket.key,
            actions: [TextButton(onPressed: _busy ? null : _send, child: _busy ? const BpmSpinner() : Text(widget.action))],
          ),
          body: SafeArea(
            top: false,
            child: Column(
              children: [
                Expanded(
                  child: TextField(
                    controller: _text,
                    autofocus: true,
                    enabled: !_busy,
                    expands: true,
                    maxLines: null,
                    minLines: null,
                    keyboardType: TextInputType.multiline,
                    textCapitalization: TextCapitalization.sentences,
                    textAlignVertical: TextAlignVertical.top,
                    style: text.bodyLarge,
                    decoration: InputDecoration(
                      hintText: widget.hint,
                      filled: false,
                      border: InputBorder.none,
                      enabledBorder: InputBorder.none,
                      focusedBorder: InputBorder.none,
                      disabledBorder: InputBorder.none,
                      contentPadding: const EdgeInsets.all(BpmTokens.edge),
                    ),
                  ),
                ),
                MentionPicker(controller: _text, people: widget.ticket.mentionable, draft: _draft),
              ],
            ),
          ),
        ),
      ),
    );
  }

  // A text with formatting: shown as it is, under a note that it is changed on the web; nothing to send.
  Widget _readOnly() {
    final t = widget.ticket;
    return Scaffold(
      backgroundColor: BpmTokens.surface,
      appBar: PushedBar(title: widget.title, subtitle: t.key),
      body: SafeArea(
        top: false,
        child: ListView(
          padding: const EdgeInsets.all(BpmTokens.edge),
          children: [
            const InfoLine(Tk.formattedOnWeb, icon: Icons.info_outline_rounded, tone: Tone.info),
            const SizedBox(height: BpmTokens.lg),
            RichTextView(
              widget.initial,
              mentions: t.mentions,
              files: t.richFiles,
            ),
          ],
        ),
      ),
    );
  }
}
