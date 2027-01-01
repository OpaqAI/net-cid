namespace NetCid.Tests;

/// <summary>Examples copied from the did:key specification, https://w3c-ccg.github.io/did-key-spec/.</summary>
internal static class DidKeySpecVectors
{
    /// <summary>The ML-DSA-87 example, without its <c>did:key:</c> prefix (read 2027-01-01).</summary>
    public const string MlDsa87 =
        "ukiQMrTEkiWcCW3Lhgb_hCTmmrwFY59JQ8AVsmif_zkMBSbLvxmp6F6fTUjFZv1Zrqw0QDVtDhv9rDXB07dVwKNXjX37X3rZd2Xz" +
        "pHEHdhPuYhHAqAqd8ZXKjBqqQJLYv9O82eBmV7Wl7uS3LeT2LcUBM3DPxon5drWFERa_dPsmc1TQi451Q0I1vziy-YXFIGVHlSDL" +
        "QB00AcDo0m051ewtNfb5RX_JfNEmPmtwTTMImSOeS7nUT7rtDTLkGsvfFGeNUbfn3s7qDsl-gcPgkLZ8APoOGpDAkZyuQMpZF-AF" +
        "JmJ90ls4J7Co8y3brTyLyA-UuB5931QN-LQfIwvX2fGGJpcbdmdO00ndG9lMXIjl_78YhWJqcmdBKaXo4l-jvECFU0S8p5SEDlnt" +
        "W2Dw5MEepOxUyRWifsxpMvrhKh0Cf6Dm-WwRxXW6TectEO0ZdwshJo6F81zbcUT5-3zMGienKH2yc0OFC5T0ns1KUkLQel-X9Hmf" +
        "fatem6fcnIccT1N0lcT8dIjBf8IiX7Tp26ceJuxnh1K2gbmpUogfMO4bhG8L7TNOHxp_5uC9pUYpP04f4VMoEtkCv8aECV6Wa8CG" +
        "I537pi1LIC_RNyEyhzWkjqScwf4uKe6DKCijikFQgyORQfLOIrnCl0qkS7D-dxBL0PiyI3IblgGX12qwWxTqoJlY8QJeRloJ-J9U" +
        "YrDHjGj_HIdn6IwE7dRGtWCHmtNQJPx_Q_i5YXl3FiS-lHTAyR3DTz2fW6bslu73cncauXzLrdUSEopaSEiMBFhIUExMAc0w-8Rq" +
        "olAjqTvQgHJVpGgtHzMKBlou6bW8B0comKDdtaQM9WNuGmDOYCb-J-4u2V-4xOVgU9T1lWNhsTlqLnPft_8gU-I52Y6ZUwJj6meR" +
        "JkehSRlca-Jxh9OTQot7lD1PwLNTyF7zBny2CDTkRn8yIY1WAy8CsUO1wXh5KXc9hy8xSNLIPJCftk_PhyhiDFMVWFl_e3RrCq6u" +
        "1CBVFdDggm2VGaA2TCxedvK6bOLwR9kTbFsF_f_qeXTlrT2j4c6a0KTIL34GuTqO40AOX4GIjz4V4SS9A3NPQHWnAzTRivmUvAbR" +
        "-_hQMPObFpTm9YXAXi0W7JRYBBcsR8MI5sfOqi5PN0AZatHB9QKnO3BXDrvMsquMky2KbH5Ort53yQ0l1k1dWVV3kHvUlH9MuFLn" +
        "5NjU1Yre7lRVl_BtMz2Meeyg0uj8MaRx5olWQmd6Bp522lcWtdUV1rorzwmVJUV9BvQQdykUDGkFyc0asVRF_yTeDwW-vrDB40Jq" +
        "vE-VRM-ywNiMcKfgSW2SrsDUOfjJO1HCXQhAMhwxPqceJZPjLZdpX5jBvWQ9O7OwW75yOSVwwRBSqYRNSINxcprb4QwXDGJiv_2f" +
        "ik-dFcbv9XookWKzViAFBZ09Gy4IdC5EcsnSBis-raTQ6F8SVn0Ut1FRjseXhIkDpY7VGgDDi-ToVlPONw8lmrgqYhX-eofkCg1k" +
        "n71_w-ERr1eOTbyO1PWNgZIp1seaFbieyiqPInrcP7xouULLQDHVH4wp4R5Oo2M0XGCRrVhseuanstMd26dSWjhTVMYlEhjTaJ6e" +
        "mlKXjDuTWwy_1_U5298sQ7g2ESwV29t1q1OuD1GUat6Zpqo8YDaXHIIPeRZTHBloqUb_JZEamaq1VjtbRwzo9Ls4xlbVrbTv7MtO" +
        "dUK7f6Eh5PvUhr9wWHjDJDNcP5qhOX0DsHRLlpQjduvESkE557dw9SGdCmX7uEK2kQTRAbgU2HWw3VjNzcZsPgvEdQXOTDDou0U1" +
        "nDXwTIQwRUqmgIwbreysPE0YDhjcrAs66utALILM99uhJTDYIGCV1lWrO_s86Hk3XhyB6huAoULBY1kdhl6AKNrtVwVBYnDhZ4V_" +
        "6CwCuTYAZ_8eMnFqvvlMgLz3wRxJbsjK4gvR3xi43wXRK-qYt4sDisJtKwp62WC7jBzK6o2fewzlSoBvVeEycMomQu0i14mVRFoA" +
        "y1mFMKts2JKn9tO-7Mn9Cgu5c8heVKh9-MmH-b-6-6TeUIvbtPLdyEHCJZIxH_MRb0U_HEzUCubEYvJ7Ry-JKgnn5OwfwJ9aOaLw" +
        "_uAjcALkBTVd-eG6Si5b1aXgoGq3amN_6Y0l4kn0iRXeaIuCWxV2A0rwIpKxub2ckmaYR9oU94tH4leGkSLOtpNKEcPpbBLsnH0V" +
        "jItVpje73hD78A558G9btgucFMNhEDUcBMmBI6cA_WLOfBis-lWWM8hQlqz88cgAXRtPXc1hSWkZvlqGrQUZbMgWf8Af568-fiic" +
        "HRKk-NEKJiWy5Q_v7QDdRzxefwUjOOrDIsCsZ-8cpXI37TjQF4RQYwCyLOLKOX-ooXbO5qqJVg9bBLyFvz9LxD07VIXeqpSqMfUT" +
        "DQ4G7nhCzappPV15oEcOPrVzrkUpq542qcFUXEOkM3mPJ0AneCKbyEhV5doOQkujFLtgcCW_-zOloXdM9e7MSgq9VlPW2rz2rvRr" +
        "VTwY3zC4Kg9BZc6YwzMy2mIdKGPOSr3zYfTDedYmMKZbV9NrY1DxBnr6R2lXMqKdUCOCY5jIzSj8ANstvF35j2ZPXHPfb0MOMHrf" +
        "BVRzhwjKqfK1D_UW2byin_MpxIJlW7HZ6US8N_TdFgnOO0dceGktUz7_Alxxtfzb_i9lsMydmg_00E2CmrYbi2ujWjjAudTensDx" +
        "eYfnE4h7AhLWnPPPcfMuaPiN5Raoo6BRP0eebWo153ntMGl7ARcOX3Vn7GeZirEuwFoyvW2ZkM0diOrkofDQ1E21pPOb76sTz5VS" +
        "E7mnPYM1ULTfD9Ed-9TCQ87Lxqz5m2OYrwhrVAdcrAMGX3pfuN-RBvraOdhoAJbp2kJe2NM2AbnXzYWPFMEbHHpMaEDGDIy9h8zZ" +
        "vBK-Jb507sGYkhQd3vphTcFbKTXETIrY80gPnI0018m0TznYPp2pTUURggY09L86R-LP28JxoojI88mhf5EwV-q-7JXm_dauzjvq" +
        "zenjYmYnWXJ-QebO1_07HKMFGqFkoB29N7HNbWvdKoTQEfqfZHwxz96fIJZcXni1G8Qgnq-7EWSdX5Hny3jOmD14oXfGqQSD0OGM" +
        "0RmuFGL-gjGf_ImhNjI0FcbwyHv5P3opRGro4q_5F1-DFv9mAggBFfbVQsEkpl08xpFwppmPqt-_7rZAz-TbUGxGPcPi12jxF-jl" +
        "PzoSBOJfpQjUteRjQUoNhDDpcNCyTx4h_1RDywjtC4W5m3ac3ahhYNOJD_MCONUQX7c2Z9WuurRDm9ay5HHcbuiE43ST2F_LDT6q" +
        "t5GDGJIqjJNhcbgglqoNrzKqp3guZwwtpG5oq9fCuY7ZD2ivordXTfeQFhtXK5aujmwTcsjD0u-15k-VVE2p3FOGkZ2XHKDVZkeg" +
        "5Ey3enGTFq3hgCa4fo4h0vrrGizE5W71QmlBwX9tqpZz2Crnxj9I1bxnaqjw";
}
