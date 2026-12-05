export const jobGroups = [
  { label: '防护', jobs: [['pld', '骑士'], ['war', '战士'], ['drk', '暗黑骑士'], ['gnb', '绝枪战士']] },
  { label: '治疗', jobs: [['whm', '白魔法师'], ['sch', '学者'], ['ast', '占星术士'], ['sge', '贤者']] },
  { label: '输出', jobs: [
    ['mnk', '武僧'], ['drg', '龙骑士'], ['nin', '忍者'], ['sam', '武士'], ['rpr', '钐镰客'], ['vpr', '蝰蛇剑士'],
    ['brd', '吟游诗人'], ['mch', '机工士'], ['dnc', '舞者'],
    ['blm', '黑魔法师'], ['smn', '召唤师'], ['rdm', '赤魔法师'], ['pct', '绘灵法师'],
  ] },
  { label: '限定特职', jobs: [['blu', '青魔法师'], ['bst', '驯兽师']] },
  { label: '能工巧匠', jobs: [
    ['crp', '刻木匠'], ['bsm', '锻铁匠'], ['arm', '铸甲匠'], ['gsm', '雕金匠'],
    ['ltw', '制革匠'], ['wvr', '裁衣匠'], ['alc', '炼金术士'], ['cul', '烹调师'],
  ] },
  { label: '大地使者', jobs: [['min', '采矿工'], ['btn', '园艺工'], ['fsh', '捕鱼人']] },
] as const

const baseClasses = [
  ['gla', '剑术师'], ['pgl', '格斗家'], ['mrd', '斧术师'], ['lnc', '枪术师'], ['arc', '弓箭手'],
  ['cnj', '幻术师'], ['thm', '咒术师'], ['acn', '秘术师'], ['rog', '双剑师'],
] as const

type Job = (typeof jobGroups)[number]['jobs'][number]
export type JobId = Job[0]
type ClassJobId = JobId | (typeof baseClasses)[number][0]

export interface JobProgress {
  current: JobId | null
  levels: Partial<Record<JobId, number | null>>
}

export interface JobSyncNotice {
  message: string
  action?: 'retry' | 'login'
}

const groupedJobs = jobGroups.flatMap(group => Array.from<Job>(group.jobs))
const names = new Map<ClassJobId, string>([...groupedJobs, ...baseClasses])
export const jobName = (id: ClassJobId) => names.get(id) ?? id
export const jobIcon = (id: ClassJobId) => `${import.meta.env.BASE_URL}images/jobs/${id}.png`

const lobbyJobs: readonly (ClassJobId | null)[] = [
  null, 'gla', 'pgl', 'mrd', 'lnc', 'arc', 'cnj', 'thm',
  'crp', 'bsm', 'arm', 'gsm', 'ltw', 'wvr', 'alc', 'cul', 'min', 'btn', 'fsh',
  'pld', 'mnk', 'war', 'drg', 'brd', 'whm', 'blm', 'acn', 'smn', 'sch', 'rog',
  'nin', 'mch', 'drk', 'ast', 'sam', 'rdm', 'blu', 'gnb', 'dnc', 'rpr', 'sge', 'vpr', 'pct', 'bst',
]

function lobbyJob(id: number | null) {
  return id === null ? null : lobbyJobs[id] ?? null
}

export function lobbyJobName(id: number | null) {
  const job = lobbyJob(id)
  return job ? jobName(job) : null
}

export function lobbyJobIcon(id: number | null) {
  const job = lobbyJob(id)
  return job ? jobIcon(job) : undefined
}

export function communityJobProgress(levels: Record<string, number>, classJobId: number | null): JobProgress | undefined {
  const results: JobProgress['levels'] = {}
  for (const [id, name] of groupedJobs) {
    if (Object.hasOwn(levels, name)) results[id] = levels[name]
  }
  if (!Object.keys(results).length) return undefined
  const job = lobbyJob(classJobId)
  const current = groupedJobs.find(([id]) => id === job)?.[0] ?? null
  return { current, levels: results }
}
