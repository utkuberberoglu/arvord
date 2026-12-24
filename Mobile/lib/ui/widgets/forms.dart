import 'package:flutter/material.dart';

import '../../l10n/strings.dart';
import '../bpm_tokens.dart';

/// Asks before a step that cannot be undone (DESIGN.md "Dialog"): the way back, and the action in red.
Future<bool> confirmStep(
  BuildContext context, {
  required String title,
  required String line,
  required String action,
  String keep = S.cancel,
}) async =>
    await showDialog<bool>(
      context: context,
      builder: (dialog) => AlertDialog(
        title: Text(title),
        content: Text(line),
        actions: [
          OutlinedButton(onPressed: () => Navigator.of(dialog).pop(false), child: Text(keep)),
          FilledButton(
            style: FilledButton.styleFrom(backgroundColor: BpmTokens.error),
            onPressed: () => Navigator.of(dialog).pop(true),
            child: Text(action),
          ),
        ],
      ),
    ) ??
    false;

/// A field's label above it (DESIGN.md "Text field").
class FieldLabel extends StatelessWidget {
  const FieldLabel(this.text, {super.key});
  final String text;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.only(top: BpmTokens.lg, bottom: BpmTokens.xs),
    child: Text(text, style: Theme.of(context).textTheme.labelMedium?.copyWith(color: BpmTokens.textStrong)),
  );
}

/// The server's refusal, as it words it, above the form's action.
class ErrorBanner extends StatelessWidget {
  const ErrorBanner(this.text, {super.key});
  final String text;

  @override
  Widget build(BuildContext context) => Semantics(
    liveRegion: true,
    child: Container(
      margin: const EdgeInsets.only(top: BpmTokens.lg),
      padding: const EdgeInsets.all(BpmTokens.md),
      decoration: BoxDecoration(color: BpmTokens.errorBg, borderRadius: BorderRadius.circular(BpmTokens.radiusControl)),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const Icon(Icons.error_outline_rounded, color: BpmTokens.errorInk, size: BpmTokens.lineIcon),
          const SizedBox(width: BpmTokens.sm),
          Expanded(
            child: Text(text, style: Theme.of(context).textTheme.bodyMedium?.copyWith(color: BpmTokens.errorInk)),
          ),
        ],
      ),
    ),
  );
}

/// A password, hidden until the eye shows it.
class PasswordField extends StatefulWidget {
  const PasswordField({
    super.key,
    required this.controller,
    this.focusNode,
    this.autofillHints = const [AutofillHints.password],
    this.enabled = true,
    this.last = false,
    this.onSubmitted,
  });

  final TextEditingController controller;
  final FocusNode? focusNode;
  final Iterable<String> autofillHints;
  final bool enabled;

  /// The form's last field: the keyboard's action submits it.
  final bool last;
  final VoidCallback? onSubmitted;

  @override
  State<PasswordField> createState() => _PasswordFieldState();
}

class _PasswordFieldState extends State<PasswordField> {
  bool _hidden = true;

  @override
  Widget build(BuildContext context) {
    return TextField(
      controller: widget.controller,
      focusNode: widget.focusNode,
      enabled: widget.enabled,
      obscureText: _hidden,
      autocorrect: false,
      enableSuggestions: false,
      autofillHints: widget.autofillHints,
      textInputAction: widget.last ? TextInputAction.done : TextInputAction.next,
      onSubmitted: widget.last && widget.onSubmitted != null ? (_) => widget.onSubmitted!() : null,
      decoration: InputDecoration(
        suffixIcon: IconButton(
          tooltip: _hidden ? S.showPassword : S.hidePassword,
          onPressed: () => setState(() => _hidden = !_hidden),
          icon: Icon(_hidden ? Icons.visibility_rounded : Icons.visibility_off_rounded),
        ),
      ),
    );
  }
}
