// The chat's texts (EXPERIENCE.md §9); the shared ones are in l10n/strings.dart. Texts the server sends (a channel's
// name, a refusal, "the file is larger than…") are shown as they come.

class C {
  C._();

  // ---- Conversation list -----------------------------------------------------------------------------------------
  static const search = 'Search';
  static const searchLabel = 'Find a conversation, a person or a message';
  static const searchHint = 'A channel, a person or the words of a message.';
  static String searchFor(String words) => 'Search messages for “$words”';
  static String nothingFound(String words) => 'Nothing matches “$words”.';
  static const mentions = 'Mentions';
  static const searchMessages = 'Search messages';
  static const channels = 'Channels';
  static const directMessages = 'Direct messages';
  static const people = 'People';
  static const newMessage = 'New message';
  static const addDirect = 'A conversation with several people';
  static const addChannel = 'Add a channel';
  static const createChannel = 'Create a channel';
  static const browseChannels = 'Browse channels';
  static String fold(String section) => 'Hide $section';
  static String unfold(String section) => 'Show $section';
  static String mine(String text) => 'You: $text';
  static const mute = 'Mute';
  static const unmute = 'Unmute';
  static const muted = 'Muted';
  static const markRead = 'Mark as read';
  static const leaveChannel = 'Leave channel';
  static String unreadMentions(int count) => count == 1 ? '1 unread message mentions you' : '$count unread messages mention you';

  /// A conversation row for a screen reader: its name, the status word, how many unread, how many mention the reader.
  static String rowLabel(String name, {String? status, int unread = 0, int mentions = 0, bool muted = false}) => [
    name,
    ?status,
    if (unread > 0) unread == 1 ? '1 unread' : '$unread unread',
    if (mentions > 0) mentions == 1 ? '1 mentions you' : '$mentions mention you',
    if (muted) 'muted',
  ].join(', ');

  // ---- Conversation ----------------------------------------------------------------------------------------------
  static String messageIn(String label) => 'Message $label';
  static String members(int count) => count == 1 ? '1 member' : '$count members';
  static String peopleCount(int count) => count == 1 ? '1 person' : '$count people';
  static const archived = 'Archived';
  static const archivedNote = 'This channel is archived.';
  static const cannotWrite = 'You cannot write here.';
  static String startOf(String label) => 'This is the start of $label.';
  static const startOfConversation = 'This is the start of the conversation.';
  static const newLine = 'New';
  static String newMessages(int count) => count == 1 ? '1 new message' : '$count new messages';
  static const jumpToLatest = 'Jump to latest';
  static const startMeeting = 'Start a meeting';
  static const info = 'Info';
  static String typingOne(String name) => '$name is typing…';
  static String typingTwo(String first, String second) => '$first and $second are typing…';
  static const typingMany = 'Several people are typing…';
  static const channel = 'Channel';
  static const privateChannel = 'Private channel';
  static const groupConversation = 'Group conversation';

  // ---- A message -------------------------------------------------------------------------------------------------
  static const deleted = 'This message was deleted.';
  static const pinned = 'Pinned';
  static String replies(int count) => count == 1 ? '1 reply' : '$count replies';
  static String lastReply(String when) => 'Last reply $when';
  static const noReplies = 'No replies yet';
  static const olderReplies = 'Older replies load as you scroll up.';
  static const sending = 'Sending…';
  static const notSent = 'Not sent';
  static const retry = 'Retry';
  static const deleteDraft = 'Delete draft';
  static String reaction(String emoji, int count, {required bool mine}) => '$emoji, $count${mine ? ', including you' : ''}';
  static String reactionHint({required bool mine}) => mine ? 'Double tap to remove' : 'Double tap to add';
  static const addReaction = 'Add a reaction';
  static String reactWith(String emoji) => 'React with $emoji';

  // ---- Long press ------------------------------------------------------------------------------------------------
  static const replyInThread = 'Reply in thread';
  static const copyText = 'Copy text';
  static const pin = 'Pin';
  static const unpin = 'Unpin';
  static const edit = 'Edit';
  static const delete = 'Delete';
  static const react = 'React';
  static const deleteTitle = 'Delete message';
  static const deleteAsk = 'Delete this message? It cannot be undone.';

  // ---- Attachments -----------------------------------------------------------------------------------------------
  static String size(int bytes) {
    if (bytes < 1024) return '$bytes B';
    if (bytes < 1024 * 1024) return '${(bytes / 1024).round()} KB';
    return '${(bytes / 1024 / 1024).toStringAsFixed(1)} MB';
  }

  static String openPicture(String name) => 'Picture $name. Double tap to open';
  static String downloadFile(String name, String size) => '$name, $size. Double tap to open';
  static const loadAgain = 'Tap to load it again';
  static const linkExpired = 'The link to this file has expired. Try again.';

  // ---- Meeting card ----------------------------------------------------------------------------------------------
  static const meeting = 'Meeting';
  static const meetingEnded = 'Meeting ended';
  static String startedBy(String name, String since) => 'Started by $name · $since';
  static String endedLine(String length, int joined) => '$length · $joined joined';
  static const nobodyInside = 'Nobody is in it yet';
  static String inside(List<String> names) => 'In it: ${names.join(', ')}';
  static const join = 'Join';

  // ---- Composer --------------------------------------------------------------------------------------------------
  static const attach = 'Attach';
  static const send = 'Send';
  static const camera = 'Camera';
  static const photos = 'Photos';
  static const file = 'File';
  static const editing = 'Editing message';
  static const replyHint = 'Reply…';
  static const removeOrRetry = 'Remove or retry the failed file.';
  static String tooLarge(int maxBytes) => 'This file is larger than ${(maxBytes / (1024 * 1024)).round()} MB.';
  static const failed = 'Failed';
  static String removeFile(String name) => 'Remove $name';
  static String retryFile(String name) => 'Retry $name';
  static String uploading(String name) => 'Uploading $name';
  static const cameraOff = 'Camera access is off. Allow it in Settings to take a photo or join with video.';
  static const photosOff = 'Photo access is off. Allow it in Settings to attach pictures.';

  // ---- Thread ----------------------------------------------------------------------------------------------------
  static const thread = 'Thread';

  // ---- Mentions, search, pinned ----------------------------------------------------------------------------------
  static const nobodyMentioned = 'Nobody has mentioned you yet.';
  static String noMatch(String words) => 'No message matches “$words”.';
  static const pinnedMessages = 'Pinned messages';
  static const noPinned = 'No pinned messages.';
  static const inThread = 'in a thread';
  static const threadReply = 'A reply in a thread';

  // ---- Info and management ---------------------------------------------------------------------------------------
  static const channelInfo = 'Channel info';
  static const conversationInfo = 'Conversation info';
  static const public = 'Public';
  static const private = 'Private';
  static const name = 'Name';
  static const topicOptional = 'Topic (optional)';
  static const noTopic = 'No topic';
  static const editName = 'Edit name';
  static const editTopic = 'Edit topic';
  static const whoCanSee = 'Who can see it';
  static String canSee(int count) => count == 1 ? '1 person can see it' : '$count people can see it';
  static const archiveChannel = 'Archive channel';
  static const archive = 'Archive';
  static String archiveAsk(String name) => 'Archive #$name? Nobody can write in it after this.';
  static const muteLine = 'No notifications; what mentions you still counts';
  static String you(String name) => '$name (you)';
  static const noteToSelf = 'Note to self';

  // ---- New message, new channel, browse --------------------------------------------------------------------------
  static const to = 'To';
  static const findPeople = 'Type a name';
  static const next = 'Next';
  static const newChannel = 'New channel';
  static const nameHint = 'Lower case, like hr-team';
  static const create = 'Create';
  static const nobodyChosen = 'Nobody chosen yet.';
  static String chosen(int included, int denied) => '$included chosen${denied > 0 ? ' · $denied denied' : ''}';
  static const findTargets = 'Add a person, position or department';
  static const joined = 'Joined';
  static const noBrowse = 'No channels yet. Create the first one.';
  static const findChannels = 'Find a channel';

  // ---- A person --------------------------------------------------------------------------------------------------
  static const message = 'Message';
}
