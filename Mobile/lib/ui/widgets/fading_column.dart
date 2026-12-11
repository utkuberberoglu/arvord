import 'package:flutter/material.dart';

/// A column of keyed rows that fade out where they stand when they leave (a task someone else did) and fade in when
/// they come, so a live update never makes the list jump (EXPERIENCE.md §5, §17: 150 ms; at once with reduce motion).
/// Every child needs a key; each row has [gap] under it.
class FadingColumn extends StatefulWidget {
  const FadingColumn({super.key, required this.children, required this.gap});

  final List<Widget> children;
  final double gap;

  @override
  State<FadingColumn> createState() => _FadingColumnState();
}

class _Row {
  const _Row(this.child, {this.entering = false, this.leaving = false});
  final Widget child;
  final bool entering;
  final bool leaving;
  Key get key => child.key!;
}

class _FadingColumnState extends State<FadingColumn> {
  late List<_Row> _rows = [for (final child in widget.children) _Row(child)];

  @override
  void didUpdateWidget(FadingColumn old) {
    super.didUpdateWidget(old);
    final incoming = {for (final child in widget.children) child.key};
    final had = {for (final row in _rows) row.key};
    final next = <_Row>[];
    final placed = <Key>{};
    var i = 0;
    // The new rows in their order, up to (and with) the given one.
    void placeUpTo(Key? key) {
      while (i < widget.children.length) {
        final child = widget.children[i++];
        if (placed.add(child.key!)) next.add(_Row(child, entering: !had.contains(child.key)));
        if (child.key == key) return;
      }
    }

    for (final row in _rows) {
      if (incoming.contains(row.key)) {
        if (!placed.contains(row.key)) placeUpTo(row.key);
      } else {
        next.add(_Row(row.child, leaving: true)); // keeps its place while it fades
      }
    }
    placeUpTo(null);
    _rows = next;
  }

  void _gone(Key key) => setState(() => _rows.removeWhere((row) => row.key == key && row.leaving));

  @override
  Widget build(BuildContext context) => Column(
    crossAxisAlignment: CrossAxisAlignment.stretch,
    children: [
      for (final row in _rows)
        _Fade(
          key: row.key,
          entering: row.entering,
          leaving: row.leaving,
          onGone: () => _gone(row.key),
          child: Padding(
            padding: EdgeInsets.only(bottom: widget.gap),
            child: row.child,
          ),
        ),
    ],
  );
}

class _Fade extends StatefulWidget {
  const _Fade({super.key, required this.entering, required this.leaving, required this.onGone, required this.child});

  final bool entering;
  final bool leaving;
  final VoidCallback onGone;
  final Widget child;

  @override
  State<_Fade> createState() => _FadeState();
}

class _FadeState extends State<_Fade> with SingleTickerProviderStateMixin {
  late final _shown = AnimationController(vsync: this, value: widget.entering ? 0 : 1);
  late final _curve = CurvedAnimation(parent: _shown, curve: Curves.easeOut);

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _shown.duration = MediaQuery.disableAnimationsOf(context) ? Duration.zero : const Duration(milliseconds: 150);
    if (widget.entering && _shown.value == 0) _shown.forward();
  }

  @override
  void didUpdateWidget(_Fade old) {
    super.didUpdateWidget(old);
    if (widget.leaving && !old.leaving) {
      _shown.reverse().whenComplete(() {
        if (mounted && widget.leaving) widget.onGone();
      });
    } else if (!widget.leaving && old.leaving) {
      _shown.forward();
    }
  }

  @override
  void dispose() {
    _curve.dispose();
    _shown.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => IgnorePointer(
    ignoring: widget.leaving,
    child: ExcludeSemantics(
      excluding: widget.leaving,
      child: SizeTransition(
        sizeFactor: _curve,
        alignment: Alignment.topCenter,
        child: FadeTransition(opacity: _curve, child: widget.child),
      ),
    ),
  );
}
