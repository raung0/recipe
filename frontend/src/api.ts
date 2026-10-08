export interface Note {
  id: number
  text: string
}

async function checkResponse(response: Response): Promise<Response> {
  if (!response.ok) {
    const problem = await response.json().catch(() => null)
    const validation = problem?.errors?.text?.[0]
    throw new Error(validation ?? `API request failed (${response.status}). Make sure the backend is running.`)
  }
  return response
}

export async function listNotes(): Promise<Note[]> {
  const response = await checkResponse(await fetch('/api/notes'))
  return response.json()
}

export async function createNote(text: string): Promise<Note> {
  const response = await checkResponse(await fetch('/api/notes', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ text }),
  }))
  return response.json()
}

export async function deleteNote(id: number): Promise<void> {
  await checkResponse(await fetch(`/api/notes/${id}`, { method: 'DELETE' }))
}
