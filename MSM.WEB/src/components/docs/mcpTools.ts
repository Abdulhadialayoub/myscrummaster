export interface McpToolGroup {
  title: string;
  purpose: string;
  tools: { name: string; when: string; params: string; desc: string }[];
}

/** What people read about the agent tools. The AI reads its own copy in MSM.CLI/Mcp/McpStdioServer.cs; a backend test compares the names. */
export const MCP_TOOL_GROUPS: McpToolGroup[] = [
  {
    title: 'Look',
    purpose: 'Read the plan and see what the team is doing. Changes nothing.',
    tools: [
      {
        name: 'msm_get_plan',
        when: 'Seeing open tasks, or one task in full',
        params: 'item_id, status, milestone, section',
        desc: 'Lists tasks with their ids. With item_id it returns the description, acceptance criteria, and files.',
      },
      {
        name: 'msm_get_messages',
        when: 'Reading what teammates wrote',
        params: 'item_id',
        desc: 'Returns the notes on one task, or the team chat without item_id.',
      },
      {
        name: 'msm_get_diagrams',
        when: 'Learning how a feature should work',
        params: 'title',
        desc: 'Lists the diagrams of the Project Map. With title it returns the text of one diagram.',
      },
      {
        name: 'msm_get_team_activity',
        when: 'Asking who is working right now',
        params: 'branch',
        desc: 'Lists branches, changed files, and announced tasks of each teammate.',
      },
      {
        name: 'msm_get_context',
        when: 'Learning what changed recently in an area',
        params: 'query, files[]',
        desc: 'Finds related team work, commits, and pull requests.',
      },
    ],
  },
  {
    title: 'Start',
    purpose: 'Tell the team before editing, so two people do not change the same files.',
    tools: [
      {
        name: 'msm_start_task',
        when: 'Always, before editing any file',
        params: 'item_id or task_description, planned_files[], confirm',
        desc: 'Checks for conflicts, tells the team, and moves the task to In Progress. Stops and asks when a teammate is on the same files.',
      },
      {
        name: 'msm_check_overlap',
        when: 'Still deciding what to do',
        params: 'task_description, planned_files[]',
        desc: 'Only checks for conflicts. Announces nothing.',
      },
      {
        name: 'msm_claim_task',
        when: 'Rarely: only when you ask for it',
        params: 'summary, planned_files[]',
        desc: 'Announces work without checking for conflicts or changing the plan.',
      },
    ],
  },
  {
    title: 'Update',
    purpose: 'Keep the shared plan and the team up to date.',
    tools: [
      {
        name: 'msm_update_plan_item',
        when: 'Finishing or changing a task',
        params: 'item_id, status, title, description, assignee_email, linked_branch, linked_pr_url',
        desc: 'Moves a task to In Review or Done, or edits it. Only the fields you pass change.',
      },
      {
        name: 'msm_add_plan_item',
        when: 'Adding one task',
        params: 'title, description, acceptance_criteria, priority, milestone, section, assignee_email, target_files[]',
        desc: 'Adds one task. The assignee gets a notification.',
      },
      {
        name: 'msm_sync_plan',
        when: 'Sending an approved plan.md to the team',
        params: 'path',
        desc: 'Sends headings and checklist lines only. Repeating it never duplicates or deletes tasks.',
      },
      {
        name: 'msm_save_diagram',
        when: 'You ask for a use case, sequence, flow, data, or state diagram',
        params: 'title, kind, source',
        desc: 'Adds a diagram to the Project Map, or replaces the one with the same title.',
      },
      {
        name: 'msm_post_message',
        when: 'You ask the agent to tell the team something',
        params: 'text, item_id',
        desc: 'Writes a note on a task, or a team chat message without item_id. Every member is notified, and @Full Name mentions someone.',
      },
    ],
  },
  {
    title: 'Set up',
    purpose: 'Connect a new repository.',
    tools: [
      {
        name: 'msm_list_projects',
        when: 'Another tool says there is no project',
        params: 'none',
        desc: 'Lists your projects and marks the one for the open repository.',
      },
      {
        name: 'msm_create_project',
        when: 'The repository has no project and you agree',
        params: 'name, description',
        desc: 'Creates the project and returns the invite code for teammates.',
      },
    ],
  },
];
