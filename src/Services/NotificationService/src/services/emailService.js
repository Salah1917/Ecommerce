const nodemailer = require('nodemailer');

let transporter;

function getTransporter() {
  if (!transporter) {
    transporter = nodemailer.createTransport({
      host: process.env.SMTP_HOST,
      port: parseInt(process.env.SMTP_PORT || '587'),
      auth: {
        user: process.env.SMTP_USER,
        pass: process.env.SMTP_PASS,
      },
    });
  }
  return transporter;
}

async function sendEmail(to, subject, body) {
  const info = await getTransporter().sendMail({
    from: process.env.OTP_EMAIL_FROM || 'noreply@ecommerce.com',
    to,
    subject,
    text: body,
  });
  console.log(`Email sent to ${to}: ${info.messageId}`);
}

module.exports = { sendEmail };
