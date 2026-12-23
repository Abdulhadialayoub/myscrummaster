import { useEffect, useRef } from 'react';
import { playActivitySound, playConflictSound } from '../lib/sound';
import {
  normalizeActivityStatus,
  type DeveloperActivitySummaryDto,
  type NotifyFn,
  type UserProfileDto,
} from '../lib/types';

interface TeamAlertsOptions {
  token: string | null;
  user: UserProfileDto | null;
  repositoryName: string;
  developers: DeveloperActivitySummaryDto[];
  ready: boolean;
  notify: NotifyFn;
}

/** Alerts once for each new file conflict or teammate who starts coding. */
export function useTeamAlerts({
  token,
  user,
  repositoryName,
  developers,
  ready,
  notify,
}: TeamAlertsOptions): void {
  const knownConflictsRef = useRef<Set<string>>(new Set());
  const hasInitializedConflictsRef = useRef<boolean>(false);
  const knownActiveDevsRef = useRef<Set<string>>(new Set());
  const hasInitializedActiveDevsRef = useRef<boolean>(false);

  // Reset baseline conflict & active developer sets when switching project/repository or logging out
  useEffect(() => {
    hasInitializedConflictsRef.current = false;
    knownConflictsRef.current = new Set();
    hasInitializedActiveDevsRef.current = false;
    knownActiveDevsRef.current = new Set();
  }, [repositoryName, token]);

  // Detect brand-new live file conflicts across active teammates and alert with sound + toast
  useEffect(() => {
    if (!token || !user || !ready) return;

    const fileMap = new Map<string, { displayPath: string; owners: Set<string> }>();
    for (const dev of developers) {
      if (normalizeActivityStatus(dev.status) === 'Stale') continue;
      const ownerKey = dev.developerEmail.toLowerCase();

      for (const f of dev.modifiedFiles) {
        const lower = f.relativePath.trim().toLowerCase();
        if (!lower) continue;
        const entry = fileMap.get(lower) ?? { displayPath: f.relativePath, owners: new Set<string>() };
        entry.owners.add(ownerKey);
        fileMap.set(lower, entry);
      }

      for (const p of dev.plannedFiles) {
        const lower = p.trim().toLowerCase();
        if (!lower) continue;
        const entry = fileMap.get(lower) ?? { displayPath: p, owners: new Set<string>() };
        entry.owners.add(ownerKey);
        fileMap.set(lower, entry);
      }
    }

    const currentConflictKeys = new Set<string>();
    const newlyDetectedPaths: string[] = [];
    for (const [lower, info] of fileMap.entries()) {
      if (info.owners.size > 1) {
        currentConflictKeys.add(lower);
        if (hasInitializedConflictsRef.current && !knownConflictsRef.current.has(lower)) {
          newlyDetectedPaths.push(info.displayPath);
        }
      }
    }

    const currentActiveKeys = new Set<string>();
    const newlyActiveNames: string[] = [];
    for (const dev of developers) {
      if (normalizeActivityStatus(dev.status) !== 'Active') continue;
      const key = `${dev.developerEmail.toLowerCase()}|${dev.repositoryName.toLowerCase()}`;
      currentActiveKeys.add(key);
      const isSelf = dev.developerEmail.toLowerCase() === user.email.toLowerCase();
      if (hasInitializedActiveDevsRef.current && !knownActiveDevsRef.current.has(key) && !isSelf) {
        newlyActiveNames.push(dev.developerName || dev.developerEmail);
      }
    }

    knownConflictsRef.current = currentConflictKeys;
    knownActiveDevsRef.current = currentActiveKeys;
    if (!hasInitializedConflictsRef.current) {
      hasInitializedConflictsRef.current = true;
      hasInitializedActiveDevsRef.current = true;
      return;
    }

    if (newlyDetectedPaths.length > 0) {
      playConflictSound();
      const summary =
        newlyDetectedPaths.length === 1
          ? newlyDetectedPaths[0]
          : `${newlyDetectedPaths[0]} (+${newlyDetectedPaths.length - 1} more files)`;
      notify(`Live conflict detected: ${summary}`, 'error');
    } else if (newlyActiveNames.length > 0) {
      playActivitySound();
      const label =
        newlyActiveNames.length === 1
          ? newlyActiveNames[0]
          : `${newlyActiveNames[0]} (+${newlyActiveNames.length - 1} more)`;
      notify(`${label} started actively coding.`, 'info');
    }
  }, [developers, token, user, ready, notify]);
}
