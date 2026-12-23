export function ProjectsSkeleton() {
  return (
    <div className="space-y-5" aria-busy="true" aria-label="Loading projects">
      <div className="animate-pulse rounded-xl border border-white/[0.08] bg-[#111113] p-5">
        <div className="h-4 w-44 rounded bg-white/[0.08]" />
        <div className="mt-4 grid gap-3 sm:grid-cols-3">
          <div className="h-16 rounded-lg bg-white/[0.04]" />
          <div className="h-16 rounded-lg bg-white/[0.04]" />
          <div className="h-16 rounded-lg bg-white/[0.04]" />
        </div>
      </div>
    </div>
  );
}

export function ProjectDetailSkeleton() {
  return (
    <div className="space-y-5" aria-busy="true" aria-label="Loading project team">
      <div className="animate-pulse rounded-xl border border-white/[0.08] bg-[#111113] p-5">
        <div className="flex flex-wrap items-start justify-between gap-4">
          <div className="space-y-2">
            <div className="h-4 w-44 rounded bg-white/[0.08]" />
            <div className="h-3 w-32 rounded bg-white/[0.05]" />
          </div>
          <div className="h-8 w-40 rounded-lg bg-white/[0.06]" />
        </div>
        <div className="mt-5 grid gap-3 sm:grid-cols-3">
          <div className="h-16 rounded-lg bg-white/[0.04]" />
          <div className="h-16 rounded-lg bg-white/[0.04]" />
          <div className="h-16 rounded-lg bg-white/[0.04]" />
        </div>
      </div>
      <div className="animate-pulse overflow-hidden rounded-xl border border-white/[0.08] bg-[#111113]">
        <div className="border-b border-white/[0.06] px-5 py-3.5">
          <div className="h-4 w-32 rounded bg-white/[0.08]" />
        </div>
        <div className="divide-y divide-white/[0.06]">
          {[0, 1].map((i) => (
            <div key={i} className="flex items-center justify-between gap-3 px-5 py-3.5">
              <div className="flex items-center gap-3">
                <div className="h-8 w-8 rounded-full bg-white/[0.06]" />
                <div className="space-y-1.5">
                  <div className="h-3 w-28 rounded bg-white/[0.08]" />
                  <div className="h-2.5 w-36 rounded bg-white/[0.05]" />
                </div>
              </div>
              <div className="h-5 w-20 rounded-full bg-white/[0.06]" />
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}
