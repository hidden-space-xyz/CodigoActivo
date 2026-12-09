import type { TranslationKey } from '@/shared/i18n'

/**
 * Core value of the association; `stripe` is the theme variable of the brand stripe drawn above its
 * title, one logo colour per value.
 */
export interface OrganizationValue {
  readonly id: string
  readonly stripe: string
  readonly titleKey: TranslationKey
  readonly descriptionKey: TranslationKey
}

/** Kind of activity the association runs every year. */
export interface OrganizationActivity {
  readonly id: string
  readonly titleKey: TranslationKey
  readonly descriptionKey: TranslationKey
}

/** The four values the association stands for, in the order the page shows them. */
export const ORGANIZATION_VALUES: readonly OrganizationValue[] = [
  {
    id: 'free',
    stripe: 'var(--ca-orange)',
    titleKey: 'pages.about.organization.values.free.title',
    descriptionKey: 'pages.about.organization.values.free.description',
  },
  {
    id: 'inclusive',
    stripe: 'var(--ca-lime)',
    titleKey: 'pages.about.organization.values.inclusive.title',
    descriptionKey: 'pages.about.organization.values.inclusive.description',
  },
  {
    id: 'community',
    stripe: 'var(--ca-azure)',
    titleKey: 'pages.about.organization.values.community.title',
    descriptionKey: 'pages.about.organization.values.community.description',
  },
  {
    id: 'fun',
    stripe: 'var(--ca-navy)',
    titleKey: 'pages.about.organization.values.fun.title',
    descriptionKey: 'pages.about.organization.values.fun.description',
  },
]

/** The kinds of activity the association runs every year. */
export const ORGANIZATION_ACTIVITIES: readonly OrganizationActivity[] = [
  {
    id: 'workshops',
    titleKey: 'pages.about.organization.activities.workshops.title',
    descriptionKey: 'pages.about.organization.activities.workshops.description',
  },
  {
    id: 'annualDay',
    titleKey: 'pages.about.organization.activities.annualDay.title',
    descriptionKey: 'pages.about.organization.activities.annualDay.description',
  },
  {
    id: 'meetAndCode',
    titleKey: 'pages.about.organization.activities.meetAndCode.title',
    descriptionKey: 'pages.about.organization.activities.meetAndCode.description',
  },
  {
    id: 'competitions',
    titleKey: 'pages.about.organization.activities.competitions.title',
    descriptionKey: 'pages.about.organization.activities.competitions.description',
  },
]
