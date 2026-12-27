import {
  Alert,
  Button,
  Dialog,
  DialogActions,
  DialogContent,
  DialogContentText,
  DialogTitle,
  Stack,
  TextField,
} from "@mui/material"
import { useState, type FormEvent } from "react"
import { useTranslation } from "react-i18next"
import { useNavigate } from "react-router-dom"
import { invalidateApiSession } from "../../api/client"
import { text } from "../../i18n"
import { useAppDispatch } from "../../store/hooks"
import { deleteAccountAsync } from "./authSlice"
import { endSession } from "./endSession"

interface DeleteAccountDialogProps {
  email: string
  onClose: () => void
}

export function DeleteAccountDialog({ email, onClose }: DeleteAccountDialogProps) {
  const { t } = useTranslation()
  const dispatch = useAppDispatch()
  const navigate = useNavigate()
  const [typedEmail, setTypedEmail] = useState("")
  const [deleting, setDeleting] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const confirmed = typedEmail.trim().toLowerCase() === email.toLowerCase()

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    if (!confirmed || deleting) return

    setDeleting(true)
    setError(null)
    const result = await dispatch(deleteAccountAsync())

    if (deleteAccountAsync.rejected.match(result)) {
      setDeleting(false)
      setError(result.payload ?? "errors.deleteAccount")
      return
    }

    invalidateApiSession()
    endSession(dispatch)
    navigate("/")
  }

  return (
    <Dialog open onClose={deleting ? undefined : onClose} fullWidth maxWidth="xs">
      <form onSubmit={handleSubmit} noValidate>
        <DialogTitle sx={{ pb: 1 }}>{t("settings.deleteAccountTitle")}</DialogTitle>
        <DialogContent>
          <Stack gap={2}>
            <DialogContentText>{t("settings.deleteAccountWarning")}</DialogContentText>
            <DialogContentText sx={{ overflowWrap: "anywhere" }}>
              {t("settings.deleteAccountConfirm", { email })}
            </DialogContentText>
            <TextField
              label={t("auth.email")}
              type="email"
              autoComplete="off"
              value={typedEmail}
              onChange={(event) => setTypedEmail(event.target.value)}
              fullWidth
              autoFocus
              disabled={deleting}
            />
            {error && <Alert severity="error">{text(error)}</Alert>}
          </Stack>
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 2.5 }}>
          <Button onClick={onClose} color="inherit" disabled={deleting}>
            {t("common.cancel")}
          </Button>
          <Button type="submit" variant="contained" color="error" disabled={!confirmed || deleting}>
            {t("settings.deleteAccount")}
          </Button>
        </DialogActions>
      </form>
    </Dialog>
  )
}
