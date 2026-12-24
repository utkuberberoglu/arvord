import 'dart:async';

import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../app_services.dart';
import '../ui/ui.dart';
import 'flow_strings.dart';

/// Who can act on a waiting step (EXPERIENCE.md §7.4; GET / PUT api/StepDelegations/{stepId}, the web's
/// step-delegations.ts): the people the design gives it to, the list it was delegated to at the moment, the dated
/// delegates covering for someone. Whoever can act on it, or an administrator (the backend's CanChange), adds people,
/// positions and departments to that list, denies one or takes one off: each change is one request with the whole
/// list, the sheet redraws from the answer and [onChanged] lets the flow fetch again. Read-only for everyone else.
Future<void> showWhoCanAct(BuildContext context, {required String stepId, required VoidCallback onChanged}) {
  final api = AppServices.of(context).api;
  return showModalBottomSheet<void>(
    context: context,
    isScrollControlled: true,
    useSafeArea: true,
    builder: (_) => _WhoCanAct(api: api, stepId: stepId, onChanged: onChanged),
  );
}

class _WhoCanAct extends StatefulWidget {
  const _WhoCanAct({required this.api, required this.stepId, required this.onChanged});

  final ApiClient api;
  final String stepId;
  final VoidCallback onChanged;

  @override
  State<_WhoCanAct> createState() => _WhoCanActState();
}

class _WhoCanActState extends State<_WhoCanAct> {
  StepDelegationsDto? _data;
  ApiException? _error;
  String _saveProblem = '';
  bool _saving = false;

  @override
  void initState() {
    super.initState();
    unawaited(_load());
  }

  Future<void> _load() async {
    try {
      final data = StepDelegationsDto.fromJson(await widget.api.getObject('StepDelegations/${widget.stepId}'));
      if (mounted) setState(() => _data = data);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    }
  }

  // The whole list, as the step is to be delegated to it now.
  Future<void> _save(List<FlowAssigneeDto> delegates) async {
    setState(() {
      _saving = true;
      _saveProblem = '';
    });
    try {
      final request = SetStepDelegationsRequest(delegates: Assignees.requestOf(delegates));
      final answer = await widget.api.put('StepDelegations/${widget.stepId}', request.toJson());
      if (!mounted) return;
      setState(() {
        _data = StepDelegationsDto.fromJson(answer as Map<String, dynamic>);
        _saving = false;
      });
      widget.onChanged();
    } on ApiException catch (e) {
      if (mounted) {
        setState(() {
          _saving = false;
          _saveProblem = e.message;
        });
      }
    }
  }

  // Several at once: the list as it is ticked, saved as one request.
  Future<void> _add(StepDelegationsDto data) async {
    final pick = await pickAssignees(context, title: F.addPeople, multiple: true, chosen: data.delegates, load: () async => data.targets);
    if (pick != null && mounted) await _save(pick.chosen);
  }

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final data = _data;
    return ConstrainedBox(
      constraints: BoxConstraints(maxHeight: MediaQuery.sizeOf(context).height * 0.9),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edge),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(F.whoCanAct, style: text.headlineSmall),
                if (data != null && data.stepName.isNotEmpty) Text(data.stepName, style: text.bodySmall),
              ],
            ),
          ),
          SizedBox(height: BpmTokens.xs, child: _saving ? const LinearProgressIndicator() : null),
          if (_error != null)
            ErrorState(
              _error!.message,
              onRetry: () {
                setState(() => _error = null);
                unawaited(_load());
              },
            )
          else if (data == null)
            const Padding(
              padding: EdgeInsets.all(BpmTokens.xl),
              child: Center(child: CircularProgressIndicator()),
            )
          else ...[
            Flexible(
              child: ListView(
                shrinkWrap: true,
                padding: const EdgeInsets.only(bottom: BpmTokens.lg),
                children: _people(data),
              ),
            ),
            if (data.canChange)
              SafeArea(
                top: false,
                child: Padding(
                  padding: const EdgeInsets.fromLTRB(BpmTokens.edge, 0, BpmTokens.edge, BpmTokens.edge),
                  child: OutlinedButton.icon(
                    onPressed: _saving ? null : () => unawaited(_add(data)),
                    icon: const Icon(Icons.person_add_alt_rounded),
                    label: const Text(F.addPeople),
                  ),
                ),
              ),
          ],
        ],
      ),
    );
  }

  List<Widget> _people(StepDelegationsDto data) {
    final text = Theme.of(context).textTheme;
    final fromDesign = data.people.where((p) => !p.delegated && p.onBehalfOf.isEmpty).toList();
    final covering = data.people.where((p) => p.onBehalfOf.isNotEmpty).toList();
    Widget danger(String problem) => Padding(
      padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.sm, BpmTokens.edge, 0),
      child: InfoLine(problem, icon: Icons.error_outline_rounded, tone: Tone.danger),
    );
    return [
      if (!data.isWaiting)
        const Padding(padding: EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.sm, BpmTokens.edge, 0), child: InfoLine(F.notWaiting)),
      if (data.problem.isNotEmpty) danger(data.problem),
      if (_saveProblem.isNotEmpty) danger(_saveProblem),
      if (fromDesign.isNotEmpty) ...[
        const ListHeader(F.fromDesign),
        for (final person in fromDesign) _Person(userId: person.userId, name: person.name, detail: person.positionName),
      ],
      if (data.delegates.isNotEmpty || data.canChange) ...[
        const ListHeader(F.delegatedHere),
        if (data.delegates.isEmpty)
          const Padding(
            padding: EdgeInsets.symmetric(horizontal: BpmTokens.edge),
            child: InfoLine(F.nobodyDelegated),
          ),
        for (final (i, delegate) in data.delegates.indexed)
          AssigneeRow(
            target: delegate,
            busy: _saving,
            onDeny: data.canChange ? () => unawaited(_save([...data.delegates]..[i] = Assignees.denied(delegate))) : null,
            onRemove: data.canChange ? () => unawaited(_save([...data.delegates]..removeAt(i))) : null,
          ),
        if (data.canChange)
          Padding(
            padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.sm, BpmTokens.edge, 0),
            child: Text(F.delegateLine, style: text.bodySmall),
          ),
      ],
      if (covering.isNotEmpty) ...[
        const ListHeader(F.coveringHeader),
        for (final person in covering)
          _Person(userId: person.userId, name: person.name, detail: [person.positionName, F.forPerson(person.onBehalfOf)].where((t) => t.isNotEmpty).join(' · ')),
      ],
    ];
  }
}

/// A person who can act: initials, name, a muted line under it.
class _Person extends StatelessWidget {
  const _Person({required this.userId, required this.name, required this.detail});
  final String userId;
  final String name;
  final String detail;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return MergeSemantics(
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edge, vertical: BpmTokens.sm),
        child: Row(
          children: [
            PersonAvatar(name: name, userId: userId),
            const SizedBox(width: BpmTokens.md),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(name, style: text.titleSmall),
                  if (detail.isNotEmpty) Text(detail, style: text.bodySmall),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}
