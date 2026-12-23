import { useEffect, useRef, useState } from 'react';
import { playActivitySound, playSuccessSound } from '../../lib/sound';
import {
  INITIAL_PLAN_TASKS,
  MAX_DEMO_TASKS,
  PLAN_NOTICE_TIMEOUT_MS,
  QUICK_NEW_TASKS,
  STATUS_SEQUENCE,
  type DemoPlanTask,
} from './demoData';

export type DemoPlan = ReturnType<typeof useDemoPlan>;

/** Lives above the plan view so the board survives switching views. */
export function useDemoPlan(soundOn: boolean, stopTour: () => void) {
  const [planTasks, setPlanTasks] = useState<DemoPlanTask[]>(INITIAL_PLAN_TASKS);
  const [planNotice, setPlanNotice] = useState<{ id: number; text: string } | null>(null);
  const [lastAddedTaskId, setLastAddedTaskId] = useState<string | null>(null);
  const [newTaskTitle, setNewTaskTitle] = useState<string>('');
  const [newTaskOwner, setNewTaskOwner] = useState<string>('Muratcan');

  const todoListRef = useRef<HTMLDivElement>(null);
  const planNoticeIdRef = useRef(0);
  const demoTaskSeqRef = useRef(0);

  useEffect(() => {
    if (!planNotice) return;
    const timer = window.setTimeout(() => setPlanNotice(null), PLAN_NOTICE_TIMEOUT_MS);
    return () => window.clearTimeout(timer);
  }, [planNotice]);

  useEffect(() => {
    if (!lastAddedTaskId) return;

    const list = todoListRef.current;
    if (list) {
      const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
      list.scrollTo({ top: 0, behavior: reduceMotion ? 'auto' : 'smooth' });
    }

    const timer = window.setTimeout(() => setLastAddedTaskId(null), 3200);
    return () => window.clearTimeout(timer);
  }, [lastAddedTaskId]);

  function pushPlanNotice(text: string) {
    planNoticeIdRef.current += 1;
    setPlanNotice({ id: planNoticeIdRef.current, text });
  }

  function cycleTaskStatus(taskId: string) {
    stopTour();
    const current = planTasks.find((t) => t.id === taskId);
    if (!current) return;

    const idx = STATUS_SEQUENCE.indexOf(current.status);
    const nextStatus = STATUS_SEQUENCE[(idx + 1) % STATUS_SEQUENCE.length];

    setPlanTasks((prev) =>
      prev.map((t) => (t.id === taskId ? { ...t, status: nextStatus } : t))
    );
    pushPlanNotice(`Moved "${current.title}" → ${nextStatus}`);
    if (soundOn) playActivitySound(true);
  }

  function addTask() {
    stopTour();
    if (planTasks.length >= MAX_DEMO_TASKS) {
      pushPlanNotice(`Demo card limit (${MAX_DEMO_TASKS}) reached · Reset demo`);
      return;
    }

    const trimmed = newTaskTitle.trim();
    const fallback = QUICK_NEW_TASKS[planTasks.length % QUICK_NEW_TASKS.length];
    const owner = newTaskOwner || fallback.owner;
    const title = trimmed || fallback.title;
    const branch =
      owner === 'Abdulhadi'
        ? 'feature/auth'
        : owner === 'Furkan Melih'
          ? 'feature/2fa-recovery'
          : 'feature/payment-webhook';

    const created: DemoPlanTask = {
      id: `demo-${Date.now()}-${(demoTaskSeqRef.current += 1)}`,
      title,
      branch,
      owner,
      priority: 'High',
      status: 'To Do',
    };
    setPlanTasks((prev) => [created, ...prev]);
    setLastAddedTaskId(created.id);
    setNewTaskTitle('');
    pushPlanNotice(`Added "${created.title}" (${created.owner}) · Sound ready`);
    if (soundOn) playSuccessSound(true);
  }

  function resetPlan() {
    stopTour();
    setPlanTasks(INITIAL_PLAN_TASKS);
    setLastAddedTaskId(null);
    setNewTaskTitle('');
    pushPlanNotice('Demo board reset to initial state');
  }

  return {
    planTasks,
    planNotice,
    lastAddedTaskId,
    newTaskTitle,
    setNewTaskTitle,
    newTaskOwner,
    setNewTaskOwner,
    todoListRef,
    cycleTaskStatus,
    addTask,
    resetPlan,
  };
}
