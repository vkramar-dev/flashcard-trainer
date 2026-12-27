import { Card, CardContent, Link, Stack, Typography } from "@mui/material";
import { useEffect } from "react";
import { useTranslation } from "react-i18next";
import { PageContainer } from "../components/PageContainer";

interface LegalPageProps {
  name: "privacy" | "terms";
}

interface LegalSection {
  title: string;
  text: string[];
}

export default function LegalPage({ name }: LegalPageProps) {
  const { t } = useTranslation();
  const sections = t(`legal.${name}.sections`, { returnObjects: true }) as LegalSection[];

  // The links to this page are in the footer, so the previous page is usually scrolled down.
  useEffect(() => {
    window.scrollTo(0, 0);
  }, [name]);

  return (
    <PageContainer title={t(`legal.${name}.title`)} description={t("legal.updated")} maxWidth="md">
      <Card>
        <CardContent sx={{ p: { xs: 2.5, md: 4 } }}>
          <Stack gap={4}>
            {sections.map((section) => (
              <Stack key={section.title} component="section" gap={1.25}>
                <Typography variant="h6" component="h2">
                  {section.title}
                </Typography>
                {section.text.map((paragraph) => (
                  <Typography key={paragraph} variant="body2" color="text.secondary">
                    {paragraph}
                  </Typography>
                ))}
              </Stack>
            ))}

            <Stack component="section" gap={1.25}>
              <Typography variant="h6" component="h2">
                {t("about.contact")}
              </Typography>
              <Typography variant="body2" color="text.secondary">
                Volodymyr Kramar (Vladimir Kramar)
                <br />
                {t("about.email")} <Link href="mailto:vkramar.biz@gmail.com">vkramar.biz@gmail.com</Link>
              </Typography>
            </Stack>
          </Stack>
        </CardContent>
      </Card>
    </PageContainer>
  );
}
