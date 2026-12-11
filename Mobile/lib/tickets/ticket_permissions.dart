import '../api/models.g.dart';

/// The work tracker's detailed permissions (2026-11-06; the server's TicketPermissions): what a person may do in a
/// project. The server lists the caller's in `ProjectHeaderDto.allowed` (none on an archived project) and refuses
/// anything else; the screens hide what the person may not do, never offer it to fail. The codes the phone asks about.
abstract final class TicketPermission {
  static const create = 'ticket.create';
  static const edit = 'ticket.edit';
  static const transition = 'ticket.transition';
  static const assign = 'ticket.assign';
  static const schedule = 'ticket.schedule';
  static const link = 'ticket.link';
  static const delete = 'ticket.delete';
  static const watchers = 'ticket.watchers';
  static const commentAdd = 'comment.add';
  static const fileAdd = 'file.add';
  static const fileDeleteOwn = 'file.delete.own';
  static const fileDeleteAll = 'file.delete.all';
  static const worklogAdd = 'worklog.add';
}

/// The one test: whether the caller has the permission in the project.
extension ProjectPermissions on ProjectHeaderDto? {
  bool may(String permission) => this?.allowed.contains(permission) ?? false;
}
