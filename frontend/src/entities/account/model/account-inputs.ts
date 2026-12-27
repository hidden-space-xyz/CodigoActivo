import type { Gender } from '@/entities/user/@x/account'

/**
 * Values from the profile form for editing the signed-in adult's own data. Adults have no birth
 * date; they are identified by their DNI or NIE, already normalized here.
 */
export interface UpdateProfileInput {
  firstName: string
  lastName: string
  email: string
  phone: string
  /** Optional second contact phone, different from `phone`; `null` removes it. */
  secondaryPhone: string | null
  nationalId: string
  /** Agreement to receive news by email. */
  newsConsent: boolean
  gender: Gender
  /**
   * Current password, required by the API only when the email, the phone or the secondary phone
   * changes, so a stolen session alone cannot redirect the account or its contact details.
   */
  currentPassword: string | null
  /**
   * Current second-factor code, emailed or read from the authenticator, required by the API only
   * when the email changes, so a stolen session and the password cannot take the account over.
   */
  code: string | null
}

/** Change that an emailed confirmation code authorizes, and nothing else. */
type ConfirmationCodePurpose =
  'AccountDeletion' | 'EmailChange' | 'AuthenticatorSetup' | 'PermissionGrant'

/** Values needed to email the code that confirms a change. */
export interface ConfirmationCodeInput {
  /** Current password, verified before any code is emailed. */
  currentPassword: string
  /** Change the code authorizes, which the email names. */
  purpose: ConfirmationCodePurpose
}

/** Values needed to start enrolling an authenticator application. */
export interface AuthenticatorSetupInput {
  /** Current password, re-entered so a stolen session cannot replace the second factor. */
  currentPassword: string
  /** Code emailed to the account, its current second factor. */
  code: string
}

/** Password change form values; confirmation is checked by the form before this is built. */
export interface ChangePasswordInput {
  currentPassword: string
  newPassword: string
}

/** Values needed to drop the authenticator application and receive login codes by email again. */
export interface DisableAuthenticatorInput {
  /** Current password, re-entered so a stolen session cannot weaken the second factor. */
  currentPassword: string
  /** Current code of the authenticator being removed. */
  code: string
}

/** Values needed to delete the signed-in user's own account; both are verified by the API. */
export interface DeleteAccountInput {
  /** Current password, re-entered so a stolen session cannot erase the account. */
  currentPassword: string
  /** Second-factor code: the emailed confirmation code or the one the authenticator shows. */
  code: string
}

/**
 * Values for adding a minor to the household or editing one; minors have no email or phone, and
 * the parent link is supplied separately.
 */
export interface MinorInput {
  firstName: string
  lastName: string
  birthDate: string
  gender: Gender
}

/** Rating form values for an attended event; empty comments are sent as `null`. */
export interface EventRatingInput {
  /** Stars from 1 to 5, or `null` when the user leaves the event unscored. */
  score: number | null
  mostLiked: string
  leastLiked: string
  suggestions: string
}

/** Adult who registers an account, already checked and normalized by the registration form. */
interface RegistrantInput {
  readonly firstName: string
  readonly lastName: string
  readonly gender: Gender
  readonly email: string
  readonly phone: string
  /** Optional second contact phone; `null` when none was given. */
  readonly secondaryPhone: string | null
  readonly nationalId: string
  readonly newsConsent: boolean
}

/**
 * Everything a registration sends: the adult, the password, the adult's declaration of being of age
 * and the minors registered with them.
 */
export interface RegistrationInput {
  readonly adult: RegistrantInput
  readonly password: string
  /** Whether the adult declared being of age; the API refuses the registration without it. */
  readonly declaresAdult: boolean
  readonly minors: readonly MinorInput[]
}

/** New password set with the one-time code of a reset link. */
export interface ResetPasswordInput {
  readonly userId: string
  readonly otp: string
  readonly newPassword: string
}
