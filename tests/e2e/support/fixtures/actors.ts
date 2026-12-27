import { mkdir, readFile, writeFile } from 'node:fs/promises'
import path from 'node:path'

import {
  changeUserType,
  grantStaffRole,
  registerAccount,
  signIn,
  type Account,
  type Registration,
} from '../api/accounts'
import { ApiClient, type StorageState } from '../api/api-client'
import type { UserTypeName } from '../api/catalogs'
import { currentUser } from '../api/my-account'
import { environment, STATE_DIRECTORY } from '../config/environment'
import type { Mailbox } from '../mail/mailbox'

/** Someone the tests act as: their account and a signed-in API session with its cookies. */
export interface Actor {
  readonly account: Account
  readonly api: ApiClient
  readonly state: StorageState
}

/** A shared account the setup project signed in, saved for the workers. */
export type SharedActorName = 'initial-admin' | 'privacy-officer' | `administrator-${number}`

/**
 * How to create an account: what to register, its type and its staff role, which needs a member.
 */
export interface ActorOptions extends Registration {
  readonly type?: UserTypeName
  readonly admin?: boolean
  readonly editor?: boolean
}

interface SavedActor {
  readonly account: Account
  readonly state: StorageState
}

function stateFile(name: SharedActorName): string {
  return path.join(STATE_DIRECTORY, `${name}.json`)
}

/** The account the API knows for the session of `api`. */
export async function accountOf(api: ApiClient, password: string): Promise<Account> {
  const user = await currentUser(api)
  return {
    id: user.id,
    firstName: user.firstName,
    lastName: user.lastName,
    email: user.email ?? '',
    phone: user.phone ?? '',
    nationalId: user.nationalId ?? '',
    gender: user.gender,
    password,
    dependents: [],
  }
}

/** The name the administrator at `index` of the shared ones is saved under. */
export function administratorName(index: number): SharedActorName {
  return `administrator-${index}`
}

/** Saves a signed-in shared actor for the workers. */
export async function saveActor(name: SharedActorName, account: Account, api: ApiClient) {
  await mkdir(STATE_DIRECTORY, { recursive: true })
  const saved: SavedActor = { account, state: await api.storageState() }
  await writeFile(stateFile(name), JSON.stringify(saved, null, 2))
}

/** Opens the session the setup project saved for a shared actor. */
export async function loadActor(name: SharedActorName, clientAddress: string): Promise<Actor> {
  const saved = JSON.parse(await readFile(stateFile(name), 'utf8')) as SavedActor
  const api = await ApiClient.open({ clientAddress, storageState: saved.state })
  return { ...saved, api }
}

/** Signs `account` in through the API and returns it as an actor. */
export async function actorFor(
  account: Account,
  mailbox: Mailbox,
  clientAddress: string,
): Promise<Actor> {
  const api = await ApiClient.open({ clientAddress })
  await signIn(api, mailbox, account)
  return { account, api, state: await api.storageState() }
}

/**
 * The administrators the workers share, who take turns test by test because the API limits the
 * requests of each account per minute. The setup project makes them once, since each new one spends
 * a code of the initial administrator, whose address gets few per hour.
 */
export class AdminRoster {
  private constructor(
    private readonly actors: readonly Actor[],
    private turn: number,
  ) {}

  /** Opens the sessions the setup project saved, starting with the turn of `worker`. */
  static async open(clientAddress: string, worker: number): Promise<AdminRoster> {
    const names = environment.administratorEmails.map((_, index) => administratorName(index))
    const actors = await Promise.all(names.map((name) => loadActor(name, clientAddress)))
    return new AdminRoster(actors, worker)
  }

  /** The administrator of the next test. */
  next(): Actor {
    const actor = this.actors[this.turn % this.actors.length]
    if (!actor) throw new Error('The setup project saved no administrator')
    this.turn += 1
    return actor
  }

  /** Closes the sessions of the administrators. */
  async dispose(): Promise<void> {
    await Promise.all(this.actors.map((actor) => actor.api.dispose()))
  }
}

/**
 * Registers and verifies a new account, makes it an administrator or an editor or changes its type
 * through `initialAdmin` when asked, and returns it without signing it in.
 */
export async function createAccount(
  options: ActorOptions,
  anonymous: ApiClient,
  mailbox: Mailbox,
  initialAdmin: Actor,
): Promise<Account> {
  const account = await registerAccount(anonymous, mailbox, options, initialAdmin.api)
  if (options.type && options.type !== 'participant') {
    await changeUserType(initialAdmin.api, account.id, options.type)
  }
  if (options.admin) await grantStaffRole(initialAdmin.api, mailbox, account.id, 'Administrator')
  else if (options.editor) await grantStaffRole(initialAdmin.api, mailbox, account.id, 'Editor')
  return account
}
