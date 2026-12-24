import { MessagesSquare } from 'lucide-react';
import { MessageThread } from './messages/MessageThread';
import { SpotlightCard } from './reactbits/SpotlightCard';

interface TeamChatPanelProps {
  token: string;
  projectId: string | null;
  projectName?: string;
  refreshKey: string;
}

export function TeamChatPanel({ token, projectId, projectName, refreshKey }: TeamChatPanelProps) {
  if (!projectId) {
    return (
      <SpotlightCard className="p-8 text-center">
        <MessagesSquare className="mx-auto mb-2 h-8 w-8 text-zinc-600" />
        <div className="text-sm font-medium text-zinc-200">Select a project first to open its chat</div>
      </SpotlightCard>
    );
  }

  return (
    <SpotlightCard className="p-4 sm:p-5">
      <h2 className="text-sm font-medium text-zinc-100">Team Chat {projectName ? `· ${projectName}` : ''}</h2>
      <p className="mt-0.5 mb-4 text-xs text-zinc-400">
        Every project member gets a notification. To talk about one task, open it in the Project Plan and write under
        Notes.
      </p>
      <MessageThread
        key={projectId}
        token={token}
        projectId={projectId}
        refreshKey={refreshKey}
        emptyText="No messages yet. Say hello to your team."
        listClassName="h-[50vh]"
      />
    </SpotlightCard>
  );
}
