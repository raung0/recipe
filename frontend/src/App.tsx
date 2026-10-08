import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { createNote, deleteNote, listNotes } from './api'
import type { Note } from './api'
import './App.css'

function App() {
  const [notes, setNotes] = useState<Note[]>([])
  const [text, setText] = useState('')
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  useEffect(() => {
    let ignore = false
    listNotes()
      .then((data) => { if (!ignore) setNotes(data) })
      .catch((error: unknown) => {
        if (!ignore) setError(error instanceof Error ? error.message : 'Could not load notes.')
      })
      .finally(() => { if (!ignore) setLoading(false) })
    return () => { ignore = true }
  }, [])

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setBusy(true)
    setError('')
    try {
      const note = await createNote(text.trim())
      setNotes((current) => [note, ...current])
      setText('')
    } catch (error) {
      setError(error instanceof Error ? error.message : 'Could not save note.')
    } finally {
      setBusy(false)
    }
  }

  async function remove(id: number) {
    setBusy(true)
    setError('')
    try {
      await deleteNote(id)
      setNotes((current) => current.filter((note) => note.id !== id))
    } catch (error) {
      setError(error instanceof Error ? error.message : 'Could not delete note.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <main>
      <header>
        <p className="eyebrow">C# / SQLite / React + TypeScript</p>
        <h1>Your notes</h1>
        <p>A small starting point. Notes are saved in your SQLite database.</p>
      </header>
      <form onSubmit={submit}>
        <label htmlFor="note">New note</label>
        <textarea id="note" value={text} onChange={(event) => setText(event.target.value)}
          maxLength={2000} required rows={3} placeholder="Write something…" disabled={busy || loading} />
        <button type="submit" disabled={busy || loading || !text.trim()}>
          {busy ? 'Working…' : 'Save note'}
        </button>
      </form>
      {error && <p role="alert" className="error">{error}</p>}
      <section aria-label="Saved notes" aria-busy={loading}>
        {loading ? <p>Loading notes…</p> : notes.length === 0 ? <p>No notes yet.</p> : (
          <ul>
            {notes.map((note) => (
              <li key={note.id}>
                <p>{note.text}</p>
                <button type="button" className="secondary" disabled={busy}
                  aria-label={`Delete note ${note.id}`} onClick={() => remove(note.id)}>Delete</button>
              </li>
            ))}
          </ul>
        )}
      </section>
    </main>
  )
}

export default App
